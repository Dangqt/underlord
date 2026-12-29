using System;
using System.Collections.Generic;
using System.Globalization;
using Underlord.Core;

namespace Underlord.UI
{
    /// <summary>Which list has keyboard focus in the Property &amp; Handler Clipboard (Tab switches panes).</summary>
    public enum StaffClipboardTab
    {
        Staff = 0,
        Properties = 1
    }

    /// <summary>Display tone of a clipboard line (mapped to UiKit colours by StaffClipboardUI).</summary>
    public enum ClipboardTone
    {
        Neutral = 0,
        Muted = 1,
        Amber = 2,
        Green = 3,
        Red = 4
    }

    /// <summary>
    /// Status word of a staff row, computed from real Core state (StaffClipboardFormat.Build):
    ///   Working       — the staff member has something to do now (see the per-role rules on ResolveStatus)
    ///   IdleNoStation — botanist/handler whose site is missing, not owned or (botanist) not a production line
    ///   StationFull   — botanist at an owned production site whose slots are at productionMaxSlotsPerSite
    ///                   and none is ready / grown to the stage threshold yet
    ///   OutputFull    — handler with crate stock to carry but no eligible room/locker/warehouse stash with
    ///                   staffHandlerMovesPerTick free units
    ///   Unassigned    — no siteId (botanist/handler) or no/unknown city (dealer)
    ///   IdleNoStock   — dealer with no crate/pouch stock to sell, or handler with no deposit work in the crate
    ///   UnderArrest   — dealer with inactiveUntilTick &gt; tick
    ///   Quit          — StaffMember.active == false (roster history; the Core payroll skips quitters)
    /// </summary>
    public enum ClipboardStaffStatus
    {
        Working = 0,
        IdleNoStation = 1,
        StationFull = 2,
        OutputFull = 3,
        Unassigned = 4,
        IdleNoStock = 5,
        UnderArrest = 6,
        Quit = 7
    }

    /// <summary>One staff row (left list): role, name, assigned site/city, skill, wage and status word.</summary>
    public sealed class ClipboardStaffRow
    {
        public string StaffId = "";
        public string DisplayName = "";
        public string Role = "";
        public string RoleLabel = "";
        public string IconId = "";
        public string CityId = "";
        public string CityName = "";
        public string SiteId = "";
        public string SiteName = "";
        public float Skill = 1f;
        public int WagePerDay;
        public bool Active = true;
        /// <summary>True when the staff works outside the clipboard's current city (row shows the city name).</summary>
        public bool OtherCity;
        public ClipboardStaffStatus Status = ClipboardStaffStatus.Unassigned;
        public string StatusLabel = "";
        public ClipboardTone Tone = ClipboardTone.Neutral;
        /// <summary>"Botanist 1 · Botanist"</summary>
        public string Head = "";
        /// <summary>"Grow Tent · Skill 0.95 · $10/day · Working"</summary>
        public string Detail = "";
        /// <summary>Head + " · " + Detail</summary>
        public string Line = "";
    }

    /// <summary>One owned property row (right list) of the clipboard's current city, with its bottlenecks.</summary>
    public sealed class ClipboardSiteRow
    {
        public string SiteId = "";
        public string Name = "";
        public string Kind = "";
        public string KindLabel = "";
        public string District = "";
        public string CityId = "";
        public string LineId = "";
        public bool IsProduction;
        public int StaffCount;
        public int BotanistCount;
        public int HandlerCount;
        public int SlotCount;
        public int ReadySlots;
        public int MaxSlots;
        /// <summary>"2/3 slots · 1 ready" for production sites, "" otherwise.</summary>
        public string SlotSummary = "";
        /// <summary>Site-scoped bottleneck lines, in fixed order (see the Bottleneck* constants).</summary>
        public string[] Bottlenecks = new string[0];
        public bool HasBottleneck;
        /// <summary>Name (display business name, else humanised kind, else siteId).</summary>
        public string Head = "";
        /// <summary>"Kind · District · 1 staff · 2/3 slots · 1 ready"</summary>
        public string Detail = "";
        public string Line = "";
    }

    /// <summary>One hire option in the bottom hire strip (role, one-off fee, daily wage).</summary>
    public sealed class ClipboardHireOption
    {
        public string Role = "";
        public string RoleLabel = "";
        public string IconId = "";
        public int Fee;
        public int WagePerDay;
        /// <summary>"Hire Botanist — $150 fee · $10/day"</summary>
        public string Line = "";
        /// <summary>"$150 fee · $10/day"</summary>
        public string Detail = "";
    }

    /// <summary>Read-only snapshot of everything the clipboard renders (built by StaffClipboardFormat.Build).</summary>
    public sealed class StaffClipboardSnapshot
    {
        public string CityId = "";
        public string CityName = "";
        public int CleanCash;
        /// <summary>"Ashford · clean $1,240"</summary>
        public string CityLine = "";
        public ClipboardStaffRow[] Staff = new ClipboardStaffRow[0];
        public ClipboardSiteRow[] Sites = new ClipboardSiteRow[0];
        public ClipboardHireOption[] HireOptions = new ClipboardHireOption[0];
        /// <summary>City-scoped bottleneck lines (currently only "Dealer needed to sell stock").</summary>
        public string[] CityBottlenecks = new string[0];
        /// <summary>What the Bottlenecks block shows: "Site — line" for every site bottleneck, then city bottlenecks.</summary>
        public string[] Bottlenecks = new string[0];
        public int ActiveStaffCount;
        public int TotalWagePerDay;
        /// <summary>"Daily wages: $45 · 3 staff" (active staff only, the same set the Core payroll pays).</summary>
        public string WageLine = "";
        public string StaffHeader = "";
        public string SitesHeader = "";
        public string BottlenecksHeader = "";
        public string Hint = "";
        public string EmptyStaffLine = "";
        public string EmptySitesLine = "";
        public string NoBottlenecksLine = "";

        /// <summary>Fresh empty snapshot (all arrays non-null).</summary>
        public static StaffClipboardSnapshot Empty()
        {
            StaffClipboardSnapshot s = new StaffClipboardSnapshot();
            s.CityLine = "";
            s.WageLine = StaffClipboardFormat.WageLine(0, 0);
            s.StaffHeader = StaffClipboardFormat.StaffHeader;
            s.SitesHeader = StaffClipboardFormat.PropertiesHeader;
            s.BottlenecksHeader = StaffClipboardFormat.BottlenecksHeaderText;
            s.Hint = StaffClipboardFormat.Hint;
            s.EmptyStaffLine = StaffClipboardFormat.EmptyStaffLine;
            s.EmptySitesLine = StaffClipboardFormat.NoOwnedPropertyLine;
            s.NoBottlenecksLine = StaffClipboardFormat.NoBottlenecksLine;
            return s;
        }
    }

    /// <summary>
    /// Pure (BCL + Core, no UnityEngine) copy, row layout and status/bottleneck derivation for the
    /// Property &amp; Handler Clipboard (Phase 2 UI, PM T-35): assign Botanists / Handlers / Dealers to
    /// owned sites, shows daily wages and bottlenecks.
    ///
    /// Everything is read from the real Core state and catalog (WorldState / WorldCatalog / BalanceConfig /
    /// StaffRules / StashRules / ProductionSlot) — nothing is cached, nothing is written. Writable state is
    /// only changed by StaffClipboardUI through GameManager (TryHireStaff / TryAssignStaff / TryDismissStaff).
    ///
    /// EXACT bottleneck checks (Core has no bottleneck API, so these simple checks are computed from state):
    ///   "No staff assigned"                  owned site with no active botanist or handler whose siteId == the site
    ///   "Botanist needed for grow slots"     owned production site (BusinessData.lineId set) with no active botanist on it
    ///   "Handler carries output to racks"    owned production site whose line product has stock in the city crate
    ///                                        (StashRules.UnitsOf &gt; 0) and no active handler on that site
    ///   "No stash in this city"              that line product has crate stock and the city has no eligible stash
    ///                                        (stash kind room / locker / warehouse, productId "" or the line product)
    ///   "Output racks full"                  an eligible stash exists but none has staffHandlerMovesPerTick free units
    ///   "Dealer needed to sell stock"        (city-level) the city crate has any unit and no active, non-arrested
    ///                                        dealer has cityId == the city
    /// Status words are derived exactly as documented on ClipboardStaffStatus; slot checks use
    /// BalanceConfig.productionStageTicks (floor 1) and productionMaxSlotsPerSite exactly like StaffRules.
    ///
    /// Copy contract: every hint / line is single-line; Hint is 75 characters (&lt;= 76 footer budget).
    /// Never colour-only: every tone-coded row also carries its written word ("Working", "Station full",
    /// the bottleneck sentence, ...).
    /// </summary>
    public static class StaffClipboardFormat
    {
        // ------------------------------------------------------------------ copy (constants)

        public const string Title = "PROPERTY & HANDLERS";
        public const string StaffTabLabel = "Staff";
        public const string PropertiesTabLabel = "Properties";
        public const string StaffHeader = "STAFF";
        public const string PropertiesHeader = "PROPERTIES";
        public const string BottlenecksHeaderText = "BOTTLENECKS";
        public const string AssignButtonLabel = "Assign";
        public const string DismissButtonLabel = "Dismiss (U)";
        public const string HireButtonLabel = "HIRE";
        public const string Sep = " · ";
        public const string Dash = " — ";

        /// <summary>Footer hint: 75 chars (&lt;= 76 footer budget). Lists every key the clipboard handles (U dismiss included).</summary>
        public const string Hint = "[W/S] row · [Tab] pane · [Enter] act · [H] hire · [U] dismiss · [Esc] close";

        public const string EmptyStaffLine = "No staff hired — hire from the strip below.";
        public const string NoOwnedPropertyLine = "No owned property in this city.";
        public const string NotEnoughCleanLine = "Not enough clean cash.";
        public const string StaffCapLine = "Staff cap reached.";
        public const string NoStaffLine = "No staff selected.";
        public const string NoPropertyLine = "No property selected.";
        public const string NoRunLine = "No run active.";
        public const string UnassignedLine = "Unassigned.";
        public const string RefusedLine = "Action refused.";
        public const string NoBottlenecksLine = "None — property is staffed.";

        // ------------------------------------------------------------------ bottleneck lines (exact copy)

        public const string BottleneckNoStaff = "No staff assigned";
        public const string BottleneckBotanist = "Botanist needed for grow slots";
        public const string BottleneckHandler = "Handler carries output to racks";
        public const string BottleneckNoStash = "No stash in this city";
        public const string BottleneckRacksFull = "Output racks full";
        public const string BottleneckDealer = "Dealer needed to sell stock";

        // ------------------------------------------------------------------ status words (exact copy)

        public const string StatusWorking = "Working";
        public const string StatusIdleNoStation = "Idle — no station";
        public const string StatusStationFull = "Station full";
        public const string StatusOutputFull = "Output full";
        public const string StatusUnassigned = "Unassigned";
        public const string StatusIdleNoStock = "Idle — no stock";
        public const string StatusUnderArrest = "Under arrest";
        public const string StatusQuit = "Quit";

        // ------------------------------------------------------------------ role words / hire order

        public const string RoleBotanist = "Botanist";
        public const string RoleHandler = "Handler";
        public const string RoleDealer = "Dealer";
        public const string RoleFallback = "Staff";

        /// <summary>Hire strip order: Botanist, Handler, Dealer (index = StaffClipboardUI.HireRoleIndex).</summary>
        public static readonly string[] HireRoles = { StaffRoles.Botanist, StaffRoles.Handler, StaffRoles.Dealer };

        public static int HireRoleCount { get { return HireRoles.Length; } }

        /// <summary>"Botanist" / "Handler" / "Dealer" for a StaffRoles id; "" for an unknown role.</summary>
        public static string RoleLabel(string role)
        {
            string r = Clean(role).ToLowerInvariant();
            if (r == StaffRoles.Botanist) return RoleBotanist;
            if (r == StaffRoles.Handler) return RoleHandler;
            if (r == StaffRoles.Dealer) return RoleDealer;
            return "";
        }

        /// <summary>IconSprites id for a role ("botanist" / "handler" / "dealer"; "crew" fallback).</summary>
        public static string RoleIcon(string role)
        {
            string r = Clean(role).ToLowerInvariant();
            if (r == StaffRoles.Botanist || r == StaffRoles.Handler || r == StaffRoles.Dealer) return r;
            return "crew";
        }

        // ------------------------------------------------------------------ status words / tones

        public static string StatusLabel(ClipboardStaffStatus status)
        {
            switch (status)
            {
                case ClipboardStaffStatus.Working: return StatusWorking;
                case ClipboardStaffStatus.IdleNoStation: return StatusIdleNoStation;
                case ClipboardStaffStatus.StationFull: return StatusStationFull;
                case ClipboardStaffStatus.OutputFull: return StatusOutputFull;
                case ClipboardStaffStatus.Unassigned: return StatusUnassigned;
                case ClipboardStaffStatus.IdleNoStock: return StatusIdleNoStock;
                case ClipboardStaffStatus.UnderArrest: return StatusUnderArrest;
                case ClipboardStaffStatus.Quit: return StatusQuit;
                default: return StatusUnassigned;
            }
        }

        /// <summary>Working = Green; blocked/warning states = Amber; idle / unassigned / quit = Muted.</summary>
        public static ClipboardTone StatusTone(ClipboardStaffStatus status)
        {
            switch (status)
            {
                case ClipboardStaffStatus.Working: return ClipboardTone.Green;
                case ClipboardStaffStatus.StationFull: return ClipboardTone.Amber;
                case ClipboardStaffStatus.OutputFull: return ClipboardTone.Amber;
                case ClipboardStaffStatus.UnderArrest: return ClipboardTone.Amber;
                default: return ClipboardTone.Muted;
            }
        }

        // ------------------------------------------------------------------ small formatters

        /// <summary>Skill as a 2-decimal invariant number ("0.95"); NaN / infinity -> "1.00".</summary>
        public static string SkillText(float skill)
        {
            if (float.IsNaN(skill) || float.IsInfinity(skill)) return "1.00";
            return skill.ToString("0.00", CultureInfo.InvariantCulture);
        }

        /// <summary>"$45" / "$1,250" / "-$5" (invariant thousands separator).</summary>
        public static string Money(int dollars)
        {
            if (dollars < 0)
            {
                long abs = -(long)dollars;
                return "-$" + abs.ToString("N0", CultureInfo.InvariantCulture);
            }
            return "$" + dollars.ToString("N0", CultureInfo.InvariantCulture);
        }

        /// <summary>"Daily wages: $45 · 3 staff" (active staff only; negative counts clamp to 0).</summary>
        public static string WageLine(int totalWagePerDay, int staffCount)
        {
            int wage = totalWagePerDay < 0 ? 0 : totalWagePerDay;
            int count = staffCount < 0 ? 0 : staffCount;
            return "Daily wages: " + Money(wage) + Sep + count.ToString(CultureInfo.InvariantCulture) + " staff";
        }

        /// <summary>"Hire Botanist — $150 fee · $10/day"</summary>
        public static string HiringLine(string roleLabel, int fee, int wage)
        {
            string label = Clean(roleLabel);
            if (label.Length == 0) label = RoleFallback;
            return "Hire " + label + Dash + Money(fee) + " fee" + Sep + Money(wage) + "/day";
        }

        /// <summary>"Hired Botanist — $150."</summary>
        public static string HiredLine(string roleLabel, int fee)
        {
            string label = Clean(roleLabel);
            if (label.Length == 0) label = RoleFallback;
            return "Hired " + label + Dash + Money(fee) + ".";
        }

        /// <summary>"Assigned Handler 1 to Grow Tent." ("Assigned Handler 1." when the place is empty).</summary>
        public static string AssignedLine(string who, string place)
        {
            string name = Clean(who);
            if (name.Length == 0) name = RoleFallback;
            string where = Clean(place);
            if (where.Length == 0) return "Assigned " + name + ".";
            return "Assigned " + name + " to " + where + ".";
        }

        /// <summary>"Dismissed Handler 1."</summary>
        public static string DismissedLine(string who)
        {
            string name = Clean(who);
            if (name.Length == 0) name = RoleFallback;
            return "Dismissed " + name + ".";
        }

        /// <summary>"Ashford · clean $1,240" ("No run active." when the city is unknown).</summary>
        public static string CityLine(string cityName, int cleanCash)
        {
            string city = Clean(cityName);
            if (city.Length == 0) return NoRunLine;
            return city + Sep + "clean " + Money(cleanCash);
        }

        /// <summary>"Grow Tent — No staff assigned" (plain line when the site name is empty).</summary>
        public static string BottleneckLine(string siteName, string bottleneck)
        {
            string b = Clean(bottleneck);
            string site = Clean(siteName);
            if (site.Length == 0) return b;
            if (b.Length == 0) return site;
            return site + Dash + b;
        }

        /// <summary>Humanised kind id: "dive_bar" -> "Dive Bar", "grow_op" -> "Grow Op"; "" for empty.</summary>
        public static string KindLabel(string kind)
        {
            string raw = Clean(kind);
            if (raw.Length == 0) return "";
            string[] parts = raw.Split(new char[] { '_', '-', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return "";
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            for (int i = 0; i < parts.Length; i++)
            {
                string p = parts[i];
                if (p.Length == 0) continue;
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(char.ToUpperInvariant(p[0]));
                if (p.Length > 1) sb.Append(p.Substring(1).ToLowerInvariant());
            }
            return sb.ToString();
        }

        /// <summary>"2/3 slots · 1 ready" (no "ready" part when ready == 0; "2 slots" when max &lt;= 0).</summary>
        public static string SlotSummary(int slotCount, int readySlots, int maxSlots)
        {
            int count = slotCount < 0 ? 0 : slotCount;
            int ready = readySlots < 0 ? 0 : readySlots;
            string text = maxSlots > 0
                ? count.ToString(CultureInfo.InvariantCulture) + "/" + maxSlots.ToString(CultureInfo.InvariantCulture) + " slots"
                : count.ToString(CultureInfo.InvariantCulture) + " slots";
            if (ready > 0) text += Sep + ready.ToString(CultureInfo.InvariantCulture) + " ready";
            return text;
        }

        /// <summary>
        /// Turns a GameManager error string into short feedback: "insufficient clean cash: ..." becomes
        /// "Not enough clean cash."; "staff cap reached (8)" becomes "Staff cap reached."; every other
        /// message is sentence-cased and given a full stop (e.g. "not owned: 'x'" -> "Not owned: 'x'.").
        /// </summary>
        public static string MapCoreError(string error)
        {
            string e = Clean(error);
            if (e.Length == 0) return RefusedLine;
            string lower = e.ToLowerInvariant();
            if (lower.Contains("insufficient clean cash")) return NotEnoughCleanLine;
            if (lower.Contains("staff cap reached")) return StaffCapLine;
            char first = char.ToUpperInvariant(e[0]);
            string rest = e.Length > 1 ? e.Substring(1) : "";
            string line = first + rest;
            char last = line[line.Length - 1];
            if (last != '.' && last != '!' && last != '?') line += ".";
            return line;
        }

        /// <summary>The hire option line ("Hire Botanist — $150 fee · $10/day") for a role index; "" when out of range.</summary>
        public static string HiringLineFor(int roleIndex, BalanceConfig cfg)
        {
            if (roleIndex < 0 || roleIndex >= HireRoles.Length) return "";
            string role = HireRoles[roleIndex];
            return HiringLine(RoleLabel(role), StaffRules.HiringFee(role, cfg), StaffRules.WageFor(role, cfg));
        }

        // ------------------------------------------------------------------ snapshot builder

        /// <summary>Builds the clipboard snapshot for the state's current city (state.player.currentCityId).</summary>
        public static StaffClipboardSnapshot Build(WorldState state, WorldCatalog catalog, BalanceConfig cfg)
        {
            string cityId = state != null && state.player != null ? state.player.currentCityId : "";
            return Build(state, catalog, cfg, cityId);
        }

        /// <summary>
        /// Builds the clipboard snapshot for `currentCityId` (null / empty / unknown falls back to: the
        /// city of the first owned site, else the first staff member's city, else the first catalog city).
        /// Null-safe: Build(null, null, null, ...) returns an empty snapshot.
        /// </summary>
        public static StaffClipboardSnapshot Build(WorldState state, WorldCatalog catalog, BalanceConfig cfg, string currentCityId)
        {
            if (catalog == null) catalog = new WorldCatalog();
            if (cfg == null) cfg = new BalanceConfig();
            if (state == null)
            {
                StaffClipboardSnapshot none = StaffClipboardSnapshot.Empty();
                none.CityLine = NoRunLine;
                none.HireOptions = BuildHireOptions(cfg);
                return none;
            }

            StaffClipboardSnapshot snap = new StaffClipboardSnapshot();
            string cityId = ResolveCityId(state, catalog, currentCityId);
            CityState city = state.FindCity(cityId);
            snap.CityId = cityId;
            snap.Hint = Hint;
            snap.StaffHeader = StaffHeader;
            snap.SitesHeader = PropertiesHeader;
            snap.BottlenecksHeader = BottlenecksHeaderText;
            snap.EmptyStaffLine = EmptyStaffLine;
            snap.EmptySitesLine = NoOwnedPropertyLine;
            snap.NoBottlenecksLine = NoBottlenecksLine;
            snap.HireOptions = BuildHireOptions(cfg);
            snap.CleanCash = state.player != null ? state.player.cleanCash : 0;
            if (cityId.Length == 0)
            {
                snap.CityLine = NoRunLine;
                snap.WageLine = WageLine(0, 0);
                return snap;
            }

            // City display name: CityData.displayName, else the id.
            string cityName = cityId;
            CityData cityData = catalog.FindCity(cityId);
            if (cityData != null && Clean(cityData.displayName).Length > 0) cityName = Clean(cityData.displayName);
            snap.CityName = cityName;
            snap.CityLine = CityLine(cityName, snap.CleanCash);

            long tick = state.tickIndex;
            List<StaffMember> staffList = state.player != null ? state.player.staff : null;
            List<BottleStock> crate = city != null ? city.crate : null;
            int crateUnits = TotalCrateUnits(crate);

            // ---- staff rows (roster order, all cities so they can be reassigned into this city) ----
            List<ClipboardStaffRow> staffRows = new List<ClipboardStaffRow>();
            int activeCount = 0;
            int totalWage = 0;
            if (staffList != null)
            {
                for (int i = 0; i < staffList.Count; i++)
                {
                    StaffMember m = staffList[i];
                    if (m == null) continue;
                    ClipboardStaffRow row = BuildStaffRow(m, state, catalog, cfg, cityId, cityName, tick);
                    staffRows.Add(row);
                    if (m.active)
                    {
                        activeCount++;
                        int wage = m.wagePerDay > 0 ? m.wagePerDay : StaffRules.WageFor(m.role, cfg);
                        if (wage > 0) totalWage += wage;
                    }
                }
            }
            snap.Staff = staffRows.ToArray();
            snap.ActiveStaffCount = activeCount;
            snap.TotalWagePerDay = totalWage;
            snap.WageLine = WageLine(totalWage, activeCount);

            // ---- owned property rows of the current city + per-site bottlenecks ----
            List<ClipboardSiteRow> siteRows = new List<ClipboardSiteRow>();
            if (city != null)
            {
                List<string> seen = new List<string>();
                if (catalog.sites != null)
                {
                    for (int i = 0; i < catalog.sites.Count; i++)
                    {
                        BusinessSiteData site = catalog.sites[i];
                        if (site == null || site.cityId != cityId) continue;
                        BusinessState business = FindBusiness(city, site.siteId);
                        if (business == null || business.owner != OwnerIds.Player) continue;
                        seen.Add(site.siteId);
                        siteRows.Add(BuildSiteRow(site, business, cityData, city, state, catalog, cfg, staffList, crate));
                    }
                }
                // Defensive: owned businesses present in state but missing from catalog.sites.
                if (city.businesses != null)
                {
                    for (int i = 0; i < city.businesses.Count; i++)
                    {
                        BusinessState business = city.businesses[i];
                        if (business == null || business.owner != OwnerIds.Player) continue;
                        if (seen.Contains(business.siteId)) continue;
                        seen.Add(business.siteId);
                        siteRows.Add(BuildSiteRow(null, business, cityData, city, state, catalog, cfg, staffList, crate));
                    }
                }
            }
            snap.Sites = siteRows.ToArray();

            // ---- city-level bottlenecks + combined display list ----
            List<string> cityBn = new List<string>();
            if (crateUnits > 0 && !HasSellingDealer(staffList, cityId, tick)) cityBn.Add(BottleneckDealer);
            snap.CityBottlenecks = cityBn.ToArray();

            List<string> allBn = new List<string>();
            for (int i = 0; i < snap.Sites.Length; i++)
            {
                ClipboardSiteRow sr = snap.Sites[i];
                for (int b = 0; b < sr.Bottlenecks.Length; b++) allBn.Add(BottleneckLine(sr.Head, sr.Bottlenecks[b]));
            }
            for (int i = 0; i < cityBn.Count; i++) allBn.Add(cityBn[i]);
            snap.Bottlenecks = allBn.ToArray();

            return snap;
        }

        /// <summary>
        /// Current city id: the preferred id when it names a catalog city / state city, else the first
        /// city with an owned site, else the first staff member's city, else the first catalog city.
        /// </summary>
        public static string ResolveCityId(WorldState state, WorldCatalog catalog, string preferredCityId)
        {
            if (state == null) return "";
            string preferred = Clean(preferredCityId);
            if (preferred.Length > 0 && ((catalog != null && catalog.FindCity(preferred) != null) || state.FindCity(preferred) != null)) return preferred;
            if (state.cities != null && catalog != null && catalog.sites != null)
            {
                for (int i = 0; i < catalog.sites.Count; i++)
                {
                    BusinessSiteData site = catalog.sites[i];
                    if (site == null) continue;
                    CityState c = state.FindCity(site.cityId);
                    if (c == null) continue;
                    BusinessState b = FindBusiness(c, site.siteId);
                    if (b != null && b.owner == OwnerIds.Player) return site.cityId;
                }
            }
            if (state.player != null && state.player.staff != null)
            {
                for (int i = 0; i < state.player.staff.Count; i++)
                {
                    StaffMember m = state.player.staff[i];
                    if (m != null && Clean(m.cityId).Length > 0) return m.cityId;
                }
            }
            if (catalog != null && catalog.cities != null && catalog.cities.Count > 0 && catalog.cities[0] != null) return catalog.cities[0].id ?? "";
            if (state.player != null) return Clean(state.player.currentCityId);
            return "";
        }

        // ------------------------------------------------------------------ build helpers

        private static ClipboardHireOption[] BuildHireOptions(BalanceConfig cfg)
        {
            ClipboardHireOption[] options = new ClipboardHireOption[HireRoles.Length];
            for (int i = 0; i < HireRoles.Length; i++)
            {
                string role = HireRoles[i];
                ClipboardHireOption o = new ClipboardHireOption();
                o.Role = role;
                o.RoleLabel = RoleLabel(role);
                o.IconId = RoleIcon(role);
                o.Fee = StaffRules.HiringFee(role, cfg);
                o.WagePerDay = StaffRules.WageFor(role, cfg);
                o.Line = HiringLine(o.RoleLabel, o.Fee, o.WagePerDay);
                o.Detail = Money(o.Fee) + " fee" + Sep + Money(o.WagePerDay) + "/day";
                options[i] = o;
            }
            return options;
        }

        private static ClipboardStaffRow BuildStaffRow(StaffMember m, WorldState state, WorldCatalog catalog, BalanceConfig cfg,
            string cityId, string cityName, long tick)
        {
            ClipboardStaffRow row = new ClipboardStaffRow();
            row.StaffId = m.id ?? "";
            row.Role = m.role ?? "";
            row.RoleLabel = RoleLabel(m.role);
            if (row.RoleLabel.Length == 0)
            {
                string raw = Clean(m.role);
                row.RoleLabel = raw.Length > 0 ? raw : RoleFallback;
            }
            row.IconId = RoleIcon(m.role);
            row.DisplayName = Clean(m.displayName);
            if (row.DisplayName.Length == 0) row.DisplayName = row.RoleLabel;
            row.CityId = Clean(m.cityId);
            CityState memberCity = state.FindCity(row.CityId);
            row.CityName = memberCity != null ? CityNameOf(memberCity.cityId, cityId, cityName, catalog) : row.CityId;
            row.OtherCity = row.CityId.Length > 0 && row.CityId != cityId;
            row.SiteId = Clean(m.siteId);
            row.Skill = m.skill;
            row.WagePerDay = m.wagePerDay > 0 ? m.wagePerDay : StaffRules.WageFor(m.role, cfg);
            row.Active = m.active;

            if (m.role == StaffRoles.Dealer)
            {
                row.SiteName = row.CityName;
            }
            else if (row.SiteId.Length > 0)
            {
                row.SiteName = SiteNameFor(state, catalog, row.SiteId);
            }
            else
            {
                row.SiteName = "";
            }

            row.Status = ResolveStatus(m, state, catalog, cfg, tick);
            row.StatusLabel = StatusLabel(row.Status);
            row.Tone = StatusTone(row.Status);
            row.Head = row.DisplayName + Sep + row.RoleLabel;
            string place = row.SiteName.Length > 0 ? row.SiteName : StatusUnassigned;
            row.Detail = place + Sep + "Skill " + SkillText(row.Skill) + Sep + Money(row.WagePerDay) + "/day" + Sep + row.StatusLabel;
            row.Line = row.Head + Sep + row.Detail;
            return row;
        }

        private static ClipboardSiteRow BuildSiteRow(BusinessSiteData site, BusinessState business, CityData cityData, CityState city,
            WorldState state, WorldCatalog catalog, BalanceConfig cfg, List<StaffMember> staffList, List<BottleStock> crate)
        {
            ClipboardSiteRow row = new ClipboardSiteRow();
            row.SiteId = business.siteId ?? "";
            row.CityId = city.cityId ?? "";
            row.Kind = business.kind ?? (site != null ? site.kind ?? "" : "");
            row.KindLabel = KindLabel(row.Kind);
            BusinessData def = catalog.FindBusinessByKind(business.kind);
            string name = def != null ? Clean(def.displayName) : "";
            if (name.Length == 0) name = row.KindLabel;
            if (name.Length == 0) name = row.SiteId;
            row.Name = name;
            row.District = ResolveDistrict(cityData, site != null ? site.districtId : "");
            row.LineId = def != null ? Clean(def.lineId) : "";
            row.IsProduction = row.LineId.Length > 0;

            List<ProductionSlot> slots = business.productionSlots;
            int slotCount = slots != null ? slots.Count : 0;
            int ready = 0;
            if (slots != null)
            {
                for (int i = 0; i < slots.Count; i++)
                {
                    if (slots[i] != null && slots[i].ready) ready++;
                }
            }
            int maxSlots = cfg.productionMaxSlotsPerSite < 0 ? 0 : cfg.productionMaxSlotsPerSite;
            row.SlotCount = slotCount;
            row.ReadySlots = ready;
            row.MaxSlots = maxSlots;
            row.SlotSummary = row.IsProduction ? SlotSummary(slotCount, ready, maxSlots) : "";

            // Active staff on this site.
            int staffHere = 0, botanists = 0, handlers = 0;
            if (staffList != null)
            {
                for (int i = 0; i < staffList.Count; i++)
                {
                    StaffMember m = staffList[i];
                    if (m == null || !m.active || m.siteId != row.SiteId) continue;
                    if (m.role == StaffRoles.Botanist) { botanists++; staffHere++; }
                    else if (m.role == StaffRoles.Handler) { handlers++; staffHere++; }
                }
            }
            row.StaffCount = staffHere;
            row.BotanistCount = botanists;
            row.HandlerCount = handlers;

            // Bottleneck lines (fixed order).
            List<string> bn = new List<string>();
            if (staffHere == 0) bn.Add(BottleneckNoStaff);
            if (row.IsProduction && botanists == 0) bn.Add(BottleneckBotanist);

            // Line-product crate stock (first product on the site's line with crate stock).
            string lineProduct = "";
            int lineStock = 0;
            if (row.IsProduction && catalog.products != null)
            {
                for (int i = 0; i < catalog.products.Count; i++)
                {
                    ProductData p = catalog.products[i];
                    if (p == null || p.lineId != row.LineId) continue;
                    int units = StashRules.UnitsOf(crate, p.id);
                    lineStock += units;
                    if (lineProduct.Length == 0 && units > 0) lineProduct = p.id;
                }
            }
            if (row.IsProduction && lineStock > 0)
            {
                if (handlers == 0) bn.Add(BottleneckHandler);
                int moves = cfg.staffHandlerMovesPerTick < 1 ? 1 : cfg.staffHandlerMovesPerTick;
                bool anyEligible = false;
                bool anyRoom = false;
                if (state.player != null && state.player.stashes != null)
                {
                    for (int i = 0; i < state.player.stashes.Count; i++)
                    {
                        StashState stash = state.player.stashes[i];
                        if (stash == null || stash.cityId != row.CityId) continue;
                        if (stash.kind != StashKinds.Room && stash.kind != StashKinds.Locker && stash.kind != StashKinds.Warehouse) continue;
                        if (!string.IsNullOrEmpty(stash.productId) && stash.productId != lineProduct) continue;
                        anyEligible = true;
                        if (stash.capacity - stash.count >= moves) { anyRoom = true; break; }
                    }
                }
                if (!anyEligible) bn.Add(BottleneckNoStash);
                else if (!anyRoom) bn.Add(BottleneckRacksFull);
            }
            row.Bottlenecks = bn.ToArray();
            row.HasBottleneck = row.Bottlenecks.Length > 0;

            row.Head = row.Name;
            List<string> detail = new List<string>();
            if (row.KindLabel.Length > 0) detail.Add(row.KindLabel);
            if (row.District.Length > 0) detail.Add(row.District);
            detail.Add(row.StaffCount.ToString(CultureInfo.InvariantCulture) + " staff");
            if (row.SlotSummary.Length > 0) detail.Add(row.SlotSummary);
            row.Detail = string.Join(Sep, detail.ToArray());
            row.Line = row.Head + Sep + row.Detail;
            return row;
        }

        private static string ResolveDistrict(CityData cityData, string districtId)
        {
            string id = Clean(districtId);
            if (id.Length == 0 || cityData == null || cityData.districts == null) return "";
            for (int i = 0; i < cityData.districts.Count; i++)
            {
                DistrictData d = cityData.districts[i];
                if (d != null && d.id == id) return Clean(d.displayName);
            }
            return "";
        }

        private static string CityNameOf(string memberCityId, string currentCityId, string currentCityName, WorldCatalog catalog)
        {
            if (memberCityId == currentCityId) return currentCityName;
            CityData data = catalog.FindCity(memberCityId);
            if (data != null && Clean(data.displayName).Length > 0) return Clean(data.displayName);
            return memberCityId;
        }

        private static string SiteNameFor(WorldState state, WorldCatalog catalog, string siteId)
        {
            CityState city;
            BusinessState business = state.FindBusiness(siteId, out city);
            BusinessData def = business != null ? catalog.FindBusinessByKind(business.kind) : null;
            string name = def != null ? Clean(def.displayName) : "";
            return name.Length > 0 ? name : siteId;
        }

        private static BusinessState FindBusiness(CityState city, string siteId)
        {
            if (city == null || city.businesses == null || string.IsNullOrEmpty(siteId)) return null;
            for (int i = 0; i < city.businesses.Count; i++)
            {
                BusinessState b = city.businesses[i];
                if (b != null && b.siteId == siteId) return b;
            }
            return null;
        }

        private static int TotalCrateUnits(List<BottleStock> crate)
        {
            if (crate == null) return 0;
            int total = 0;
            for (int i = 0; i < crate.Count; i++)
            {
                BottleStock s = crate[i];
                if (s != null && s.count > 0) total += s.count;
            }
            return total;
        }

        private static bool HasSellingDealer(List<StaffMember> staff, string cityId, long tick)
        {
            if (staff == null) return false;
            for (int i = 0; i < staff.Count; i++)
            {
                StaffMember m = staff[i];
                if (m == null || !m.active || m.role != StaffRoles.Dealer) continue;
                if (m.cityId != cityId) continue;
                if (m.inactiveUntilTick > tick) continue;
                return true;
            }
            return false;
        }

        private static bool FindEligibleStash(WorldState state, string cityId, string productId, int moves)
        {
            if (state.player == null || state.player.stashes == null) return false;
            for (int i = 0; i < state.player.stashes.Count; i++)
            {
                StashState stash = state.player.stashes[i];
                if (stash == null || stash.cityId != cityId) continue;
                if (stash.kind != StashKinds.Room && stash.kind != StashKinds.Locker && stash.kind != StashKinds.Warehouse) continue;
                if (!string.IsNullOrEmpty(stash.productId) && stash.productId != productId) continue;
                if (stash.capacity - stash.count >= moves) return true;
            }
            return false;
        }

        /// <summary>StaffRules.PickHandlerProduct mirror (site line product with crate stock first, else first crate product).</summary>
        private static string PickHandlerProduct(WorldCatalog catalog, CityState city, BusinessData siteDef)
        {
            if (city == null || city.crate == null || catalog == null || catalog.products == null) return "";
            if (siteDef != null && !string.IsNullOrEmpty(siteDef.lineId))
            {
                for (int i = 0; i < catalog.products.Count; i++)
                {
                    ProductData p = catalog.products[i];
                    if (p != null && p.lineId == siteDef.lineId && StashRules.UnitsOf(city.crate, p.id) > 0) return p.id;
                }
            }
            for (int i = 0; i < catalog.products.Count; i++)
            {
                ProductData p = catalog.products[i];
                if (p != null && StashRules.UnitsOf(city.crate, p.id) > 0) return p.id;
            }
            return "";
        }

        /// <summary>
        /// Status word from real state — see ClipboardStaffStatus for the list. Mirrors the exact checks
        /// StaffRules.BotanistTick / HandlerTick / DealerDay perform (harvest ready, manual stage at
        /// productionStageTicks, start a slot when empty, collect trash, deposit into a stash).
        /// </summary>
        public static ClipboardStaffStatus ResolveStatus(StaffMember m, WorldState state, WorldCatalog catalog, BalanceConfig cfg, long tick)
        {
            if (m == null || state == null) return ClipboardStaffStatus.Unassigned;
            if (catalog == null) catalog = new WorldCatalog();
            if (cfg == null) cfg = new BalanceConfig();
            if (!m.active) return ClipboardStaffStatus.Quit;

            if (m.role == StaffRoles.Dealer)
            {
                if (string.IsNullOrEmpty(m.cityId)) return ClipboardStaffStatus.Unassigned;
                CityState dealerCity = state.FindCity(m.cityId);
                if (dealerCity == null) return ClipboardStaffStatus.Unassigned;
                if (m.inactiveUntilTick > tick) return ClipboardStaffStatus.UnderArrest;
                bool stock = TotalCrateUnits(dealerCity.crate) > 0 || PouchHasStock(m, state);
                return stock ? ClipboardStaffStatus.Working : ClipboardStaffStatus.IdleNoStock;
            }

            if (m.role != StaffRoles.Botanist && m.role != StaffRoles.Handler) return ClipboardStaffStatus.Unassigned;
            if (string.IsNullOrEmpty(m.siteId)) return ClipboardStaffStatus.Unassigned;

            CityState city;
            BusinessState business = state.FindBusiness(m.siteId, out city);
            if (business == null || business.owner != OwnerIds.Player) return ClipboardStaffStatus.IdleNoStation;
            BusinessData def = catalog.FindBusinessByKind(business.kind);

            if (m.role == StaffRoles.Botanist)
            {
                if (def == null || string.IsNullOrEmpty(def.lineId)) return ClipboardStaffStatus.IdleNoStation;
                List<ProductionSlot> slots = business.productionSlots;
                int count = slots != null ? slots.Count : 0;
                int stageTicks = cfg.productionStageTicks < 1 ? 1 : cfg.productionStageTicks;
                bool actionable = count == 0; // step 3: no slot yet -> start the line slot
                for (int i = 0; i < count && !actionable; i++)
                {
                    ProductionSlot slot = slots[i];
                    if (slot == null) continue;
                    if (slot.ready) actionable = true;                            // step 1: harvest
                    else if (slot.progressTicks >= stageTicks) actionable = true; // step 2: manual stage
                }
                if (actionable) return ClipboardStaffStatus.Working;
                int maxSlots = cfg.productionMaxSlotsPerSite < 0 ? 0 : cfg.productionMaxSlotsPerSite;
                if (maxSlots > 0 && count >= maxSlots) return ClipboardStaffStatus.StationFull;
                return ClipboardStaffStatus.Working;
            }

            // Handler
            if (def != null && !string.IsNullOrEmpty(def.lineId) && (business.productionSlots == null || business.productionSlots.Count == 0))
                return ClipboardStaffStatus.Working; // (a) starts the line slot
            if (business.waste > 0) return ClipboardStaffStatus.Working; // (b) collects trash
            if (city == null) return ClipboardStaffStatus.IdleNoStock;
            int moves = cfg.staffHandlerMovesPerTick < 1 ? 1 : cfg.staffHandlerMovesPerTick;
            string productId = PickHandlerProduct(catalog, city, def);
            if (string.IsNullOrEmpty(productId)) return ClipboardStaffStatus.IdleNoStock;
            if (StashRules.UnitsOf(city.crate, productId) < moves) return ClipboardStaffStatus.IdleNoStock;
            if (FindEligibleStash(state, city.cityId, productId, moves)) return ClipboardStaffStatus.Working;
            // Crate stock to carry but no stash with room (including no stash at all): outputs are blocked.
            return ClipboardStaffStatus.OutputFull;
        }

        private static bool PouchHasStock(StaffMember m, WorldState state)
        {
            if (m == null || string.IsNullOrEmpty(m.containerId) || state.player == null || state.player.containers == null) return false;
            for (int i = 0; i < state.player.containers.Count; i++)
            {
                ContainerState c = state.player.containers[i];
                if (c == null || c.id != m.containerId) continue;
                if (c.kind != ContainerKinds.Dealer) return false;
                return ContainerRules.CountUnits(c, null) > 0;
            }
            return false;
        }

        private static string Clean(string value)
        {
            return (value ?? "").Trim();
        }
    }
}
