#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using NUnit.Framework;
using Underlord.Core;
using Underlord.UI;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// Phase 2 UI (PM T-35) — Property &amp; Handler Clipboard. EditMode fixture for the pure
    /// StaffClipboardFormat (Scripts/Gameplay/Economy/StaffClipboardFormat.cs, namespace Underlord.UI):
    /// copy constants, formatters, the snapshot builder driven by a REAL GameManager (staff hires /
    /// assignments / production slots / crate / stashes), staff status words and the bottleneck checks.
    /// Wrapped in #if UNITY_EDITOR so Tools/CoreVerifier (which compiles Tests/EditMode without the
    /// gameplay assembly) stays unchanged; run here by Unity's Test Runner and the temp harness.
    /// </summary>
    [TestFixture]
    public class StaffClipboardFormatTests
    {
        private const string Ashford = "ashford";
        private const string CityB = "city_b";
        private const string GrowSite = "ashford_grow";
        private const string SpurSite = "ashford_spur";
        private const string CitybSite = "city_b_bar";
        private const string Herb = "herb";
        private const string Chips = "chips";

        private BalanceConfig _cfg;
        private WorldCatalog _catalog;

        [SetUp]
        public void SetUp()
        {
            GameEvents.Reset();
            _cfg = NewConfig();
            _catalog = BuildCatalog();
        }

        [TearDown]
        public void TearDown()
        {
            GameEvents.Reset();
        }

        private static BalanceConfig NewConfig()
        {
            BalanceConfig cfg = new BalanceConfig();
            cfg.startingCityId = Ashford;
            cfg.rivalExpansionBaseChancePerMille = 0;
            cfg.undercoverChancePerMille = 0;
            cfg.staffDealerRobbedChancePerMille = 0;
            cfg.staffDealerArrestedChancePerMille = 0;
            cfg.clockLockHour = 0;
            cfg.wakeHour = 0;
            return cfg;
        }

        private static WorldCatalog BuildCatalog()
        {
            WorldCatalog c = new WorldCatalog();
            CityData ashford = new CityData { id = Ashford, displayName = "Ashford", startingFactionId = "reds", unlockLevel = 1 };
            ashford.districts.Add(new DistrictData { id = "docks", displayName = "Docks", kind = "industrial" });
            ashford.businessSites.Add(GrowSite);
            ashford.businessSites.Add(SpurSite);
            c.cities.Add(ashford);
            CityData cityB = new CityData { id = CityB, displayName = "City B", startingFactionId = "blues", unlockLevel = 2 };
            cityB.businessSites.Add(CitybSite);
            c.cities.Add(cityB);

            c.sites.Add(new BusinessSiteData { siteId = GrowSite, cityId = Ashford, kind = "grow_op", incomePerTick = 14, integrityMax = 100, districtId = "docks" });
            c.sites.Add(new BusinessSiteData { siteId = SpurSite, cityId = Ashford, kind = "dive_bar", incomePerTick = 25, integrityMax = 100 });
            c.sites.Add(new BusinessSiteData { siteId = CitybSite, cityId = CityB, kind = "dive_bar", incomePerTick = 20, integrityMax = 100 });

            c.businesses.Add(new BusinessData { id = "grow_op", displayName = "Back-Room Grow", kind = "grow_op", askPrice = 220, hasLab = true, lineId = "bud" });
            c.businesses.Add(new BusinessData { id = "dive_bar", displayName = "The Rusty Spur", kind = "dive_bar", askPrice = 300 });

            c.products.Add(new ProductData { id = Herb, displayName = "Heartland Green", baseCost = 8, baseValue = 24, maxIngredients = 2, harvestQuality = true, lineId = "bud" });
            c.products.Add(new ProductData { id = Chips, displayName = "House Chips", baseCost = 8, baseValue = 32, maxIngredients = 3 });
            return c;
        }

        private GameManager NewGame(BalanceConfig cfg = null)
        {
            GameManager gm = new GameManager(cfg ?? _cfg, _catalog);
            gm.NewGame();
            return gm;
        }

        /// <summary>New game owning the Ashford grow site + the Rusty Spur; +500 clean cash (500 total).</summary>
        private GameManager Owned(BalanceConfig cfg = null)
        {
            GameManager gm = NewGame(cfg);
            Assert.IsTrue(gm.TryBuyBusiness(GrowSite, 0).success, "buy grow site");
            Assert.IsTrue(gm.TryBuyBusiness(SpurSite, 0).success, "buy spur");
            gm.AddCleanCash(500);
            return gm;
        }

        private static StaffClipboardSnapshot Snap(GameManager gm)
        {
            return StaffClipboardFormat.Build(gm.State, gm.Catalog, gm.Config);
        }

        private static void AddCrate(GameManager gm, string cityId, string productId, int count)
        {
            CityState city = gm.State.FindCity(cityId);
            city.crate.Add(new BottleStock(productId, 100, count));
        }

        private static StashState AddStash(GameManager gm, string kind, string cityId, string productId, int count, int capacity)
        {
            StashState s = new StashState();
            s.id = "stash_test_" + (gm.State.player.stashes.Count + 1);
            s.kind = kind;
            s.cityId = cityId;
            s.productId = productId;
            s.count = count;
            s.capacity = capacity;
            gm.State.player.stashes.Add(s);
            return s;
        }

        private static StaffMember AddStaff(GameManager gm, string id, string role, string cityId, string siteId)
        {
            StaffMember m = new StaffMember();
            m.id = id;
            m.role = role;
            m.displayName = StaffClipboardFormat.RoleLabel(role) + " 9";
            m.cityId = cityId;
            m.siteId = siteId;
            m.wagePerDay = StaffRules.WageFor(role, gm.Config);
            m.skill = 1f;
            m.active = true;
            gm.State.player.staff.Add(m);
            return m;
        }

        private static void AssertLines(string[] expected, string[] actual)
        {
            Assert.AreEqual(expected.Length, actual.Length, "line count (actual: " + string.Join(" | ", actual) + ")");
            for (int i = 0; i < expected.Length; i++)
                Assert.AreEqual(expected[i], actual[i], "line " + i);
        }

        private static bool Has(string[] lines, string line)
        {
            if (lines == null) return false;
            for (int i = 0; i < lines.Length; i++) if (lines[i] == line) return true;
            return false;
        }

        private static ClipboardStaffRow Row(StaffClipboardSnapshot snap, string staffId)
        {
            for (int i = 0; i < snap.Staff.Length; i++) if (snap.Staff[i].StaffId == staffId) return snap.Staff[i];
            return null;
        }

        private static ClipboardSiteRow Site(StaffClipboardSnapshot snap, string siteId)
        {
            for (int i = 0; i < snap.Sites.Length; i++) if (snap.Sites[i].SiteId == siteId) return snap.Sites[i];
            return null;
        }

        // ------------------------------------------------------------------ copy / formatters

        [Test]
        public void RoleLabels_AndIcons()
        {
            Assert.AreEqual("Botanist", StaffClipboardFormat.RoleLabel("botanist"));
            Assert.AreEqual("Handler", StaffClipboardFormat.RoleLabel("handler"));
            Assert.AreEqual("Dealer", StaffClipboardFormat.RoleLabel("dealer"));
            Assert.AreEqual("Botanist", StaffClipboardFormat.RoleLabel(" Botanist "));
            Assert.AreEqual("", StaffClipboardFormat.RoleLabel("courier"));
            Assert.AreEqual("", StaffClipboardFormat.RoleLabel(null));
            Assert.AreEqual("botanist", StaffClipboardFormat.RoleIcon("botanist"));
            Assert.AreEqual("handler", StaffClipboardFormat.RoleIcon("handler"));
            Assert.AreEqual("dealer", StaffClipboardFormat.RoleIcon("dealer"));
            Assert.AreEqual("crew", StaffClipboardFormat.RoleIcon("nope"));
            Assert.AreEqual("crew", StaffClipboardFormat.RoleIcon(null));
            Assert.AreEqual(3, StaffClipboardFormat.HireRoles.Length);
            Assert.AreEqual("botanist", StaffClipboardFormat.HireRoles[0]);
            Assert.AreEqual("handler", StaffClipboardFormat.HireRoles[1]);
            Assert.AreEqual("dealer", StaffClipboardFormat.HireRoles[2]);
        }

        [Test]
        public void StatusLabels_AreExactWords_AndNeverColourOnly()
        {
            Assert.AreEqual("Working", StaffClipboardFormat.StatusLabel(ClipboardStaffStatus.Working));
            Assert.AreEqual("Idle — no station", StaffClipboardFormat.StatusLabel(ClipboardStaffStatus.IdleNoStation));
            Assert.AreEqual("Station full", StaffClipboardFormat.StatusLabel(ClipboardStaffStatus.StationFull));
            Assert.AreEqual("Output full", StaffClipboardFormat.StatusLabel(ClipboardStaffStatus.OutputFull));
            Assert.AreEqual("Unassigned", StaffClipboardFormat.StatusLabel(ClipboardStaffStatus.Unassigned));
            Assert.AreEqual("Idle — no stock", StaffClipboardFormat.StatusLabel(ClipboardStaffStatus.IdleNoStock));
            Assert.AreEqual("Under arrest", StaffClipboardFormat.StatusLabel(ClipboardStaffStatus.UnderArrest));
            Assert.AreEqual("Quit", StaffClipboardFormat.StatusLabel(ClipboardStaffStatus.Quit));
            // tones: Working green, blocked amber, idle/unassigned/quit muted
            Assert.AreEqual(ClipboardTone.Green, StaffClipboardFormat.StatusTone(ClipboardStaffStatus.Working));
            Assert.AreEqual(ClipboardTone.Amber, StaffClipboardFormat.StatusTone(ClipboardStaffStatus.StationFull));
            Assert.AreEqual(ClipboardTone.Amber, StaffClipboardFormat.StatusTone(ClipboardStaffStatus.OutputFull));
            Assert.AreEqual(ClipboardTone.Amber, StaffClipboardFormat.StatusTone(ClipboardStaffStatus.UnderArrest));
            Assert.AreEqual(ClipboardTone.Muted, StaffClipboardFormat.StatusTone(ClipboardStaffStatus.IdleNoStation));
            Assert.AreEqual(ClipboardTone.Muted, StaffClipboardFormat.StatusTone(ClipboardStaffStatus.IdleNoStock));
            Assert.AreEqual(ClipboardTone.Muted, StaffClipboardFormat.StatusTone(ClipboardStaffStatus.Unassigned));
            Assert.AreEqual(ClipboardTone.Muted, StaffClipboardFormat.StatusTone(ClipboardStaffStatus.Quit));
        }

        [Test]
        public void Formatters_Money_Skill_Wage_Hire_Feedback()
        {
            Assert.AreEqual("0.95", StaffClipboardFormat.SkillText(0.95f));
            Assert.AreEqual("1.00", StaffClipboardFormat.SkillText(1f));
            Assert.AreEqual("1.00", StaffClipboardFormat.SkillText(float.NaN));
            Assert.AreEqual("1.00", StaffClipboardFormat.SkillText(float.PositiveInfinity));
            Assert.AreEqual("$45", StaffClipboardFormat.Money(45));
            Assert.AreEqual("$1,250", StaffClipboardFormat.Money(1250));
            Assert.AreEqual("$0", StaffClipboardFormat.Money(0));
            Assert.AreEqual("-$5", StaffClipboardFormat.Money(-5));

            Assert.AreEqual("Daily wages: $45 · 3 staff", StaffClipboardFormat.WageLine(45, 3));
            Assert.AreEqual("Daily wages: $0 · 0 staff", StaffClipboardFormat.WageLine(0, 0));
            Assert.AreEqual("Daily wages: $0 · 0 staff", StaffClipboardFormat.WageLine(-10, -2));

            Assert.AreEqual("Hire Botanist — $150 fee · $10/day", StaffClipboardFormat.HiringLine("Botanist", 150, 10));
            Assert.AreEqual("Hire Handler — $120 fee · $8/day", StaffClipboardFormat.HiringLineFor(1, _cfg));
            Assert.AreEqual("Hire Dealer — $100 fee · $12/day", StaffClipboardFormat.HiringLineFor(2, _cfg));
            Assert.AreEqual("", StaffClipboardFormat.HiringLineFor(3, _cfg));
            Assert.AreEqual("Hire Staff — $0 fee · $0/day", StaffClipboardFormat.HiringLine("", 0, 0));

            Assert.AreEqual("Hired Botanist — $150.", StaffClipboardFormat.HiredLine("Botanist", 150));
            Assert.AreEqual("Assigned Handler 1 to Grow Tent.", StaffClipboardFormat.AssignedLine("Handler 1", "Grow Tent"));
            Assert.AreEqual("Assigned Handler 1.", StaffClipboardFormat.AssignedLine("Handler 1", ""));
            Assert.AreEqual("Dismissed Handler 1.", StaffClipboardFormat.DismissedLine("Handler 1"));
            Assert.AreEqual("Ashford · clean $1,240", StaffClipboardFormat.CityLine("Ashford", 1240));
            Assert.AreEqual("No run active.", StaffClipboardFormat.CityLine("", 0));
            Assert.AreEqual("Grow Tent — No staff assigned", StaffClipboardFormat.BottleneckLine("Grow Tent", "No staff assigned"));
            Assert.AreEqual("No staff assigned", StaffClipboardFormat.BottleneckLine("", "No staff assigned"));
        }

        [Test]
        public void KindLabel_SlotSummary_MapCoreError()
        {
            Assert.AreEqual("Dive Bar", StaffClipboardFormat.KindLabel("dive_bar"));
            Assert.AreEqual("Grow Op", StaffClipboardFormat.KindLabel("grow_op"));
            Assert.AreEqual("Headquarters", StaffClipboardFormat.KindLabel("headquarters"));
            Assert.AreEqual("", StaffClipboardFormat.KindLabel(""));
            Assert.AreEqual("", StaffClipboardFormat.KindLabel(null));

            Assert.AreEqual("2/3 slots · 1 ready", StaffClipboardFormat.SlotSummary(2, 1, 3));
            Assert.AreEqual("0/3 slots", StaffClipboardFormat.SlotSummary(0, 0, 3));
            Assert.AreEqual("2 slots", StaffClipboardFormat.SlotSummary(2, 0, 0));
            Assert.AreEqual("0 slots", StaffClipboardFormat.SlotSummary(-1, -1, 0));

            Assert.AreEqual("Not enough clean cash.", StaffClipboardFormat.MapCoreError("insufficient clean cash: need $150, have $10"));
            Assert.AreEqual("Staff cap reached.", StaffClipboardFormat.MapCoreError("staff cap reached (8)"));
            Assert.AreEqual("Not owned: 'x'.", StaffClipboardFormat.MapCoreError("not owned: 'x'"));
            Assert.AreEqual("Staff has quit: 'staff_01'.", StaffClipboardFormat.MapCoreError("staff has quit: 'staff_01'"));
            Assert.AreEqual("Action refused.", StaffClipboardFormat.MapCoreError(""));
            Assert.AreEqual("Action refused.", StaffClipboardFormat.MapCoreError(null));
            Assert.AreEqual("Already done.", StaffClipboardFormat.MapCoreError("already done."));
        }

        [Test]
        public void Copy_HintAndConstants_WithinBudget_ExactWording()
        {
            Assert.AreEqual("PROPERTY & HANDLERS", StaffClipboardFormat.Title);
            Assert.AreEqual("[W/S] row · [Tab] pane · [Enter] act · [H] hire · [U] dismiss · [Esc] close", StaffClipboardFormat.Hint);
            Assert.LessOrEqual(StaffClipboardFormat.Hint.Length, 76, "hint <= 76 chars");
            Assert.AreEqual(75, StaffClipboardFormat.Hint.Length, "hint is 75 chars");
            Assert.IsTrue(StaffClipboardFormat.Hint.Contains("[U] dismiss"), "U dismiss is listed");
            Assert.AreEqual("No owned property in this city.", StaffClipboardFormat.NoOwnedPropertyLine);
            Assert.AreEqual("Not enough clean cash.", StaffClipboardFormat.NotEnoughCleanLine);
            Assert.AreEqual("Unassigned.", StaffClipboardFormat.UnassignedLine);
            Assert.AreEqual("No staff assigned", StaffClipboardFormat.BottleneckNoStaff);
            Assert.AreEqual("Botanist needed for grow slots", StaffClipboardFormat.BottleneckBotanist);
            Assert.AreEqual("Handler carries output to racks", StaffClipboardFormat.BottleneckHandler);
            Assert.AreEqual("No stash in this city", StaffClipboardFormat.BottleneckNoStash);
            Assert.AreEqual("Output racks full", StaffClipboardFormat.BottleneckRacksFull);
            Assert.AreEqual("Dealer needed to sell stock", StaffClipboardFormat.BottleneckDealer);
            string[] all = { StaffClipboardFormat.Title, StaffClipboardFormat.StaffTabLabel, StaffClipboardFormat.PropertiesTabLabel,
                StaffClipboardFormat.StaffHeader, StaffClipboardFormat.PropertiesHeader, StaffClipboardFormat.BottlenecksHeaderText,
                StaffClipboardFormat.AssignButtonLabel, StaffClipboardFormat.DismissButtonLabel, StaffClipboardFormat.HireButtonLabel,
                StaffClipboardFormat.Hint, StaffClipboardFormat.EmptyStaffLine, StaffClipboardFormat.NoOwnedPropertyLine,
                StaffClipboardFormat.NotEnoughCleanLine, StaffClipboardFormat.NoStaffLine, StaffClipboardFormat.NoRunLine,
                StaffClipboardFormat.UnassignedLine, StaffClipboardFormat.RefusedLine, StaffClipboardFormat.NoBottlenecksLine,
                StaffClipboardFormat.BottleneckNoStaff, StaffClipboardFormat.BottleneckBotanist, StaffClipboardFormat.BottleneckHandler,
                StaffClipboardFormat.BottleneckNoStash, StaffClipboardFormat.BottleneckRacksFull, StaffClipboardFormat.BottleneckDealer,
                StaffClipboardFormat.StatusWorking, StaffClipboardFormat.StatusIdleNoStation, StaffClipboardFormat.StatusStationFull,
                StaffClipboardFormat.StatusOutputFull, StaffClipboardFormat.StatusUnassigned, StaffClipboardFormat.StatusIdleNoStock,
                StaffClipboardFormat.StatusUnderArrest, StaffClipboardFormat.StatusQuit };
            for (int i = 0; i < all.Length; i++)
            {
                Assert.IsFalse(string.IsNullOrEmpty(all[i]), "copy " + i + " non-empty");
                Assert.IsFalse(all[i].IndexOf('\n') >= 0, "copy " + i + " single line");
            }
        }

        // ------------------------------------------------------------------ snapshot builder (real Core state)

        [Test]
        public void Build_NullState_IsEmptyAndNullSafe()
        {
            StaffClipboardSnapshot snap = StaffClipboardFormat.Build(null, null, null, null);
            Assert.IsNotNull(snap);
            Assert.AreEqual(0, snap.Staff.Length);
            Assert.AreEqual(0, snap.Sites.Length);
            Assert.AreEqual(3, snap.HireOptions.Length);
            Assert.AreEqual(0, snap.Bottlenecks.Length);
            Assert.AreEqual("Daily wages: $0 · 0 staff", snap.WageLine);
            Assert.AreEqual(StaffClipboardFormat.Hint, snap.Hint);
            Assert.AreEqual(StaffClipboardFormat.NoOwnedPropertyLine, snap.EmptySitesLine);
            Assert.AreEqual("", StaffClipboardFormat.ResolveCityId(null, null, "x"));
            Assert.AreEqual(ClipboardStaffStatus.Unassigned, StaffClipboardFormat.ResolveStatus(null, null, null, null, 0));
        }

        [Test]
        public void Build_OwnedSites_ListedForCurrentCityOnly()
        {
            GameManager gm = Owned();
            gm.TryBuyBusiness(CitybSite, 0);
            StaffClipboardSnapshot snap = Snap(gm);
            Assert.AreEqual(Ashford, snap.CityId);
            Assert.AreEqual("Ashford", snap.CityName);
            Assert.AreEqual("Ashford · clean $550", snap.CityLine);
            Assert.AreEqual(550, snap.CleanCash);
            Assert.AreEqual(2, snap.Sites.Length, "only Ashford owned sites");
            ClipboardSiteRow grow = snap.Sites[0];
            Assert.AreEqual(GrowSite, grow.SiteId);
            Assert.AreEqual("Back-Room Grow", grow.Head);
            Assert.AreEqual("grow_op", grow.Kind);
            Assert.AreEqual("Grow Op", grow.KindLabel);
            Assert.AreEqual("Docks", grow.District);
            Assert.IsTrue(grow.IsProduction);
            Assert.AreEqual("bud", grow.LineId);
            Assert.AreEqual("0/3 slots", grow.SlotSummary);
            Assert.AreEqual("Grow Op · Docks · 0 staff · 0/3 slots", grow.Detail);
            Assert.AreEqual("Back-Room Grow · Grow Op · Docks · 0 staff · 0/3 slots", grow.Line);
            ClipboardSiteRow spur = snap.Sites[1];
            Assert.AreEqual(SpurSite, spur.SiteId);
            Assert.AreEqual("The Rusty Spur", spur.Head);
            Assert.IsFalse(spur.IsProduction);
            Assert.AreEqual("", spur.SlotSummary);
            Assert.AreEqual("Dive Bar · 0 staff", spur.Detail);

            // Unowned property is never listed.
            GameManager none = NewGame();
            StaffClipboardSnapshot empty = Snap(none);
            Assert.AreEqual(0, empty.Sites.Length, "no owned property yet");
            Assert.AreEqual(0, empty.Bottlenecks.Length);
        }

        [Test]
        public void Build_StaffRows_FromRealHires_WageLineAndDetails()
        {
            GameManager gm = Owned();
            Assert.IsTrue(gm.TryHireStaff(StaffRoles.Botanist, Ashford, GrowSite).success);
            Assert.IsTrue(gm.TryHireStaff(StaffRoles.Handler, Ashford, SpurSite).success);
            Assert.IsTrue(gm.TryHireStaff(StaffRoles.Dealer, Ashford, "").success);
            // starting clean 50 + 500 = 550; fees 150 + 120 + 100 = 370 -> 180 clean
            StaffClipboardSnapshot snap = Snap(gm);
            Assert.AreEqual(180, snap.CleanCash);
            Assert.AreEqual("Ashford · clean $180", snap.CityLine);
            Assert.AreEqual(3, snap.Staff.Length);
            Assert.AreEqual(3, snap.ActiveStaffCount);
            Assert.AreEqual(30, snap.TotalWagePerDay, "10 + 8 + 12");
            Assert.AreEqual("Daily wages: $30 · 3 staff", snap.WageLine);

            ClipboardStaffRow bot = snap.Staff[0];
            Assert.AreEqual("staff_01", bot.StaffId);
            Assert.AreEqual("Botanist 1", bot.DisplayName);
            Assert.AreEqual("Botanist", bot.RoleLabel);
            Assert.AreEqual("botanist", bot.IconId);
            Assert.AreEqual(GrowSite, bot.SiteId);
            Assert.AreEqual("Back-Room Grow", bot.SiteName);
            Assert.AreEqual(10, bot.WagePerDay);
            Assert.AreEqual(ClipboardStaffStatus.Working, bot.Status, "botanist starts the line slot");
            Assert.AreEqual("Botanist 1 · Botanist", bot.Head);
            Assert.AreEqual("Back-Room Grow · Skill " + StaffClipboardFormat.SkillText(bot.Skill) + " · $10/day · Working", bot.Detail);
            Assert.AreEqual(bot.Head + " · " + bot.Detail, bot.Line);
            Assert.AreEqual("botanist", bot.Role);

            ClipboardStaffRow hand = snap.Staff[1];
            Assert.AreEqual("Handler 1", hand.DisplayName);
            Assert.AreEqual("Handler", hand.RoleLabel);
            Assert.AreEqual("handler", hand.IconId);
            Assert.AreEqual("The Rusty Spur", hand.SiteName);
            Assert.AreEqual(8, hand.WagePerDay);

            ClipboardStaffRow dealer = snap.Staff[2];
            Assert.AreEqual("Dealer 1", dealer.DisplayName);
            Assert.AreEqual("Dealer", dealer.RoleLabel);
            Assert.AreEqual("dealer", dealer.IconId);
            Assert.AreEqual("", dealer.SiteId);
            Assert.AreEqual("Ashford", dealer.SiteName);
            Assert.AreEqual(ClipboardStaffStatus.IdleNoStock, dealer.Status);
            Assert.AreEqual("Ashford · Skill " + StaffClipboardFormat.SkillText(dealer.Skill) + " · $12/day · Idle — no stock", dealer.Detail);

            // Site rows now count their staff.
            ClipboardSiteRow grow = Site(snap, GrowSite);
            Assert.AreEqual(1, grow.StaffCount);
            Assert.AreEqual(1, grow.BotanistCount);
            Assert.AreEqual(0, grow.HandlerCount);
            ClipboardSiteRow spur = Site(snap, SpurSite);
            Assert.AreEqual(1, spur.StaffCount);
            Assert.AreEqual(1, spur.HandlerCount);
        }

        [Test]
        public void Build_Status_Unassigned_NoStation_Quit_AndOtherCity()
        {
            GameManager gm = Owned();
            gm.TryBuyBusiness(CitybSite, 0);
            StaffMember unassigned = AddStaff(gm, "staff_u1", StaffRoles.Botanist, Ashford, "");
            StaffMember noStation = AddStaff(gm, "staff_n1", StaffRoles.Botanist, Ashford, SpurSite);   // dive bar, no line
            StaffMember missing = AddStaff(gm, "staff_n2", StaffRoles.Handler, Ashford, "no_such_site");
            StaffMember quitter = AddStaff(gm, "staff_q1", StaffRoles.Dealer, Ashford, "");
            quitter.active = false;
            StaffMember otherCity = AddStaff(gm, "staff_c1", StaffRoles.Handler, CityB, CitybSite);

            StaffClipboardSnapshot snap = Snap(gm);
            Assert.AreEqual(ClipboardStaffStatus.Unassigned, Row(snap, "staff_u1").Status);
            Assert.AreEqual("Unassigned", Row(snap, "staff_u1").StatusLabel);
            Assert.AreEqual("Unassigned · Skill 1.00 · $10/day · Unassigned", Row(snap, "staff_u1").Detail);

            Assert.AreEqual(ClipboardStaffStatus.IdleNoStation, Row(snap, "staff_n1").Status);
            Assert.AreEqual("Idle — no station", Row(snap, "staff_n1").StatusLabel);
            Assert.AreEqual(ClipboardStaffStatus.IdleNoStation, Row(snap, "staff_n2").Status);

            Assert.AreEqual(ClipboardStaffStatus.Quit, Row(snap, "staff_q1").Status);
            Assert.AreEqual("Quit", Row(snap, "staff_q1").StatusLabel);

            ClipboardStaffRow oc = Row(snap, "staff_c1");
            Assert.AreEqual("The Rusty Spur", oc.SiteName);
            Assert.IsTrue(oc.OtherCity, "city B staff flagged as other-city");
            Assert.AreEqual(CityB, oc.CityId);
            Assert.AreEqual("City B", oc.CityName);
            // active count excludes the quitter; the wage line follows active staff only
            Assert.AreEqual(4, snap.ActiveStaffCount, "quitter excluded");
            Assert.AreEqual(10 + 10 + 8 + 8, snap.TotalWagePerDay);
        }

        [Test]
        public void Build_BotanistStatus_StartsLine_Working_StationFull()
        {
            GameManager gm = Owned();
            AddStaff(gm, "staff_b1", StaffRoles.Botanist, Ashford, GrowSite);
            // no slots yet -> the botanist starts the line slot: Working
            Assert.AreEqual(ClipboardStaffStatus.Working, Row(Snap(gm), "staff_b1").Status);

            // fill all 3 slots with fresh growing slots (progress 0) -> Station full
            Assert.IsTrue(gm.TryStartSlot(GrowSite, "bud").success);
            Assert.IsTrue(gm.TryStartSlot(GrowSite, "bud").success);
            Assert.IsTrue(gm.TryStartSlot(GrowSite, "bud").success);
            StaffClipboardSnapshot snap = Snap(gm);
            Assert.AreEqual(3, Site(snap, GrowSite).SlotCount);
            Assert.AreEqual(3, Site(snap, GrowSite).MaxSlots);
            Assert.AreEqual("3/3 slots", Site(snap, GrowSite).SlotSummary);
            Assert.AreEqual(ClipboardStaffStatus.StationFull, Row(snap, "staff_b1").Status);
            Assert.AreEqual("Station full", Row(snap, "staff_b1").StatusLabel);

            // a slot grown to productionStageTicks (8) -> the botanist applies the manual stage: Working
            BusinessState grow = BusinessOf(gm, GrowSite);
            grow.productionSlots[0].progressTicks = 8;
            Assert.AreEqual(ClipboardStaffStatus.Working, Row(Snap(gm), "staff_b1").Status);

            // a ready slot -> harvest: Working
            grow.productionSlots[0].progressTicks = 0;
            grow.productionSlots[1].ready = true;
            snap = Snap(gm);
            Assert.AreEqual(ClipboardStaffStatus.Working, Row(snap, "staff_b1").Status);
            Assert.AreEqual(1, Site(snap, GrowSite).ReadySlots);
            Assert.AreEqual("3/3 slots · 1 ready", Site(snap, GrowSite).SlotSummary);
        }

        [Test]
        public void Build_HandlerStatus_Carry_OutputFull_NoStock_Trash()
        {
            GameManager gm = Owned();
            AddStaff(gm, "staff_h1", StaffRoles.Handler, Ashford, SpurSite);
            BusinessState spur = BusinessOf(gm, SpurSite);

            // nothing in the crate, no waste -> Idle — no stock
            Assert.AreEqual(ClipboardStaffStatus.IdleNoStock, Row(Snap(gm), "staff_h1").Status);

            // crate stock but no stash -> Output full (no eligible stash at all)
            AddCrate(gm, Ashford, Chips, 4);
            Assert.AreEqual(ClipboardStaffStatus.OutputFull, Row(Snap(gm), "staff_h1").Status);
            Assert.AreEqual("Output full", Row(Snap(gm), "staff_h1").StatusLabel);

            // stash exists but full -> Output full
            StashState room = AddStash(gm, StashKinds.Room, Ashford, Chips, 12, 12);
            Assert.AreEqual(ClipboardStaffStatus.OutputFull, Row(Snap(gm), "staff_h1").Status);

            // free room -> Working
            room.count = 11;
            Assert.AreEqual(ClipboardStaffStatus.Working, Row(Snap(gm), "staff_h1").Status);

            // a stash for another product does not count
            room.productId = Herb;
            Assert.AreEqual(ClipboardStaffStatus.OutputFull, Row(Snap(gm), "staff_h1").Status);

            // waste on the site gives the handler a job even with nothing to carry
            GameManager gm2 = Owned();
            AddStaff(gm2, "staff_h2", StaffRoles.Handler, Ashford, SpurSite);
            BusinessOf(gm2, SpurSite).waste = 2;
            Assert.AreEqual(ClipboardStaffStatus.Working, Row(Snap(gm2), "staff_h2").Status);

            // handler at a production site with no slots -> starts the line slot: Working
            GameManager gm3 = Owned();
            AddStaff(gm3, "staff_h3", StaffRoles.Handler, Ashford, GrowSite);
            Assert.AreEqual(ClipboardStaffStatus.Working, Row(Snap(gm3), "staff_h3").Status);

            // unused fixture value (keeps the fixture explicit for a second crate stock case)
            Assert.AreEqual(0, spur.waste);
        }

        [Test]
        public void Build_DealerStatus_Working_IdleNoStock_Arrest_Quit()
        {
            GameManager gm = Owned();
            StaffMember dealer = AddStaff(gm, "staff_d1", StaffRoles.Dealer, Ashford, "");
            Assert.AreEqual(ClipboardStaffStatus.IdleNoStock, Row(Snap(gm), "staff_d1").Status);
            AddCrate(gm, Ashford, Chips, 4);
            Assert.AreEqual(ClipboardStaffStatus.Working, Row(Snap(gm), "staff_d1").Status);

            dealer.inactiveUntilTick = gm.State.tickIndex + 48;
            Assert.AreEqual(ClipboardStaffStatus.UnderArrest, Row(Snap(gm), "staff_d1").Status);
            dealer.inactiveUntilTick = gm.State.tickIndex;   // arrested until <= tick: free again
            Assert.AreEqual(ClipboardStaffStatus.Working, Row(Snap(gm), "staff_d1").Status);

            dealer.active = false;
            Assert.AreEqual(ClipboardStaffStatus.Quit, Row(Snap(gm), "staff_d1").Status);

            // dealer in an unknown city -> Unassigned
            StaffMember lost = AddStaff(gm, "staff_d2", StaffRoles.Dealer, "nowhere", "");
            Assert.AreEqual(ClipboardStaffStatus.Unassigned, Row(Snap(gm), "staff_d2").Status);
            Assert.IsNotNull(lost);
        }

        [Test]
        public void Build_Bottlenecks_UnstaffedProductionSite()
        {
            GameManager gm = Owned();
            StaffClipboardSnapshot snap = Snap(gm);
            ClipboardSiteRow grow = Site(snap, GrowSite);
            ClipboardSiteRow spur = Site(snap, SpurSite);
            AssertLines(new[] { StaffClipboardFormat.BottleneckNoStaff, StaffClipboardFormat.BottleneckBotanist }, grow.Bottlenecks);
            AssertLines(new[] { StaffClipboardFormat.BottleneckNoStaff }, spur.Bottlenecks);
            Assert.IsTrue(grow.HasBottleneck);
            Assert.AreEqual(3, snap.Bottlenecks.Length);
            Assert.AreEqual("Back-Room Grow — No staff assigned", snap.Bottlenecks[0]);
            Assert.AreEqual("Back-Room Grow — Botanist needed for grow slots", snap.Bottlenecks[1]);
            Assert.AreEqual("The Rusty Spur — No staff assigned", snap.Bottlenecks[2]);

            // a botanist on the grow site clears both grow-site staffing lines
            gm.TryHireStaff(StaffRoles.Botanist, Ashford, GrowSite);
            snap = Snap(gm);
            grow = Site(snap, GrowSite);
            AssertLines(new string[0], grow.Bottlenecks);
            Assert.IsFalse(grow.HasBottleneck);
            // the spur still has no staff
            AssertLines(new[] { StaffClipboardFormat.BottleneckNoStaff }, Site(snap, SpurSite).Bottlenecks);
        }

        [Test]
        public void Build_Bottlenecks_HandlerRacks_NoStash_Full_ThenRoom()
        {
            GameManager gm = Owned();
            AddCrate(gm, Ashford, Herb, 4);
            StaffClipboardSnapshot snap = Snap(gm);
            ClipboardSiteRow grow = Site(snap, GrowSite);
            Assert.IsTrue(Has(grow.Bottlenecks, StaffClipboardFormat.BottleneckHandler), "handler carries output");
            Assert.IsTrue(Has(grow.Bottlenecks, StaffClipboardFormat.BottleneckNoStash), "no stash yet");
            Assert.IsTrue(Has(snap.Bottlenecks, "Back-Room Grow — Handler carries output to racks"));
            Assert.IsTrue(Has(snap.Bottlenecks, "Back-Room Grow — No stash in this city"));

            // a full room for the line product -> Output racks full (not "No stash")
            StashState room = AddStash(gm, StashKinds.Room, Ashford, Herb, 12, 12);
            snap = Snap(gm);
            grow = Site(snap, GrowSite);
            Assert.IsTrue(Has(grow.Bottlenecks, StaffClipboardFormat.BottleneckRacksFull), "racks full");
            Assert.IsFalse(Has(grow.Bottlenecks, StaffClipboardFormat.BottleneckNoStash), "stash exists now");
            Assert.IsTrue(Has(snap.Bottlenecks, "Back-Room Grow — Output racks full"));

            // free room -> both storage lines clear
            room.count = 5;
            snap = Snap(gm);
            grow = Site(snap, GrowSite);
            Assert.IsFalse(Has(grow.Bottlenecks, StaffClipboardFormat.BottleneckRacksFull));
            Assert.IsFalse(Has(grow.Bottlenecks, StaffClipboardFormat.BottleneckNoStash));
            Assert.IsTrue(Has(grow.Bottlenecks, StaffClipboardFormat.BottleneckHandler), "still no handler assigned");

            // a handler on the site clears the handler line
            gm.TryHireStaff(StaffRoles.Handler, Ashford, GrowSite);
            snap = Snap(gm);
            grow = Site(snap, GrowSite);
            Assert.IsFalse(Has(grow.Bottlenecks, StaffClipboardFormat.BottleneckHandler));
            Assert.IsFalse(Has(grow.Bottlenecks, StaffClipboardFormat.BottleneckNoStaff));
        }

        [Test]
        public void Build_Bottlenecks_DealerNeededToSellStock()
        {
            GameManager gm = Owned();
            StaffClipboardSnapshot snap = Snap(gm);
            Assert.AreEqual(0, snap.CityBottlenecks.Length, "nothing to sell yet");
            Assert.IsFalse(Has(snap.Bottlenecks, "Dealer needed to sell stock"));

            AddCrate(gm, Ashford, Chips, 2);
            snap = Snap(gm);
            Assert.IsTrue(Has(snap.CityBottlenecks, StaffClipboardFormat.BottleneckDealer));
            Assert.IsTrue(Has(snap.Bottlenecks, "Dealer needed to sell stock"));
            // the per-site lists stay site-scoped
            Assert.IsFalse(Has(Site(snap, GrowSite).Bottlenecks, StaffClipboardFormat.BottleneckDealer));

            Assert.IsTrue(gm.TryHireStaff(StaffRoles.Dealer, Ashford, "").success);
            snap = Snap(gm);
            Assert.IsFalse(Has(snap.CityBottlenecks, StaffClipboardFormat.BottleneckDealer), "a dealer sells it");

            // an arrested dealer does not count
            StaffMember dealer = gm.State.player.staff[0];
            dealer.inactiveUntilTick = gm.State.tickIndex + 48;
            snap = Snap(gm);
            Assert.IsTrue(Has(snap.CityBottlenecks, StaffClipboardFormat.BottleneckDealer), "arrested dealer doesn't sell");

            // a dealer in another city does not count either
            dealer.inactiveUntilTick = 0;
            dealer.cityId = CityB;
            snap = Snap(gm);
            Assert.IsTrue(Has(snap.CityBottlenecks, StaffClipboardFormat.BottleneckDealer), "other-city dealer");
        }

        [Test]
        public void Build_WageLine_ActiveOnly_AndRoleWageFallback()
        {
            GameManager gm = Owned();
            StaffMember a = AddStaff(gm, "staff_01", StaffRoles.Botanist, Ashford, GrowSite);
            a.wagePerDay = 0;   // falls back to StaffRules.WageFor(Botanist) = 10
            StaffMember b = AddStaff(gm, "staff_02", StaffRoles.Dealer, Ashford, "");
            b.wagePerDay = 25;  // explicit wage wins
            StaffMember q = AddStaff(gm, "staff_03", StaffRoles.Handler, Ashford, SpurSite);
            q.active = false;   // quitters are not paid
            StaffClipboardSnapshot snap = Snap(gm);
            Assert.AreEqual(2, snap.ActiveStaffCount);
            Assert.AreEqual(35, snap.TotalWagePerDay);
            Assert.AreEqual("Daily wages: $35 · 2 staff", snap.WageLine);
            Assert.AreEqual(10, Row(snap, "staff_01").WagePerDay);
            Assert.AreEqual(25, Row(snap, "staff_02").WagePerDay);
        }

        [Test]
        public void Build_HireOptions_ComeFromBalanceConfig()
        {
            StaffClipboardSnapshot snap = Snap(Owned());
            Assert.AreEqual(3, snap.HireOptions.Length);
            Assert.AreEqual("botanist", snap.HireOptions[0].Role);
            Assert.AreEqual("Botanist", snap.HireOptions[0].RoleLabel);
            Assert.AreEqual(150, snap.HireOptions[0].Fee);
            Assert.AreEqual(10, snap.HireOptions[0].WagePerDay);
            Assert.AreEqual("Hire Botanist — $150 fee · $10/day", snap.HireOptions[0].Line);
            Assert.AreEqual("$150 fee · $10/day", snap.HireOptions[0].Detail);
            Assert.AreEqual("handler", snap.HireOptions[1].Role);
            Assert.AreEqual(120, snap.HireOptions[1].Fee);
            Assert.AreEqual(8, snap.HireOptions[1].WagePerDay);
            Assert.AreEqual("dealer", snap.HireOptions[2].Role);
            Assert.AreEqual(100, snap.HireOptions[2].Fee);
            Assert.AreEqual(12, snap.HireOptions[2].WagePerDay);
            Assert.AreEqual("Hire Dealer — $100 fee · $12/day", snap.HireOptions[2].Line);

            BalanceConfig tweaked = NewConfig();
            tweaked.staffHiringFeeDealer = 250;
            tweaked.staffWageDealer = 18;
            StaffClipboardSnapshot snap2 = Snap(Owned(tweaked));
            Assert.AreEqual(250, snap2.HireOptions[2].Fee);
            Assert.AreEqual("Hire Dealer — $250 fee · $18/day", snap2.HireOptions[2].Line);
            Assert.AreEqual("Hire Botanist — $150 fee · $10/day", snap2.HireOptions[0].Line, "other roles unchanged");
        }

        [Test]
        public void Build_CityFallback_WhenPreferredCityUnknown()
        {
            GameManager gm = Owned();
            // no city given: falls back to the first owned-site city (Ashford)
            StaffClipboardSnapshot snap = StaffClipboardFormat.Build(gm.State, gm.Catalog, gm.Config, "");
            Assert.AreEqual(Ashford, snap.CityId);
            Assert.AreEqual(2, snap.Sites.Length);
            snap = StaffClipboardFormat.Build(gm.State, gm.Catalog, gm.Config, "atlantis");
            Assert.AreEqual(Ashford, snap.CityId);

            // explicit City B: only City B properties, no Ashford ones
            StaffClipboardSnapshot cityB = StaffClipboardFormat.Build(gm.State, gm.Catalog, gm.Config, CityB);
            Assert.AreEqual(CityB, cityB.CityId);
            Assert.AreEqual("City B", cityB.CityName);
            Assert.AreEqual(0, cityB.Sites.Length, "nothing owned in City B yet");
            Assert.AreEqual(StaffClipboardFormat.NoOwnedPropertyLine, cityB.EmptySitesLine);

            // fresh game with nothing owned: first catalog city
            GameManager fresh = NewGame();
            Assert.AreEqual(Ashford, StaffClipboardFormat.ResolveCityId(fresh.State, fresh.Catalog, ""));
        }

        [Test]
        public void Build_LongRoster_KeepsEveryRowInRosterOrder()
        {
            GameManager gm = Owned();
            for (int i = 0; i < 8; i++)
            {
                StaffMember m = AddStaff(gm, "staff_" + (i + 1).ToString("00"), i % 2 == 0 ? StaffRoles.Botanist : StaffRoles.Handler, Ashford, GrowSite);
                m.displayName = "Hand " + (i + 1);
            }
            StaffClipboardSnapshot snap = Snap(gm);
            Assert.AreEqual(8, snap.Staff.Length);
            for (int i = 0; i < 8; i++)
            {
                Assert.AreEqual("staff_" + (i + 1).ToString("00"), snap.Staff[i].StaffId);
                Assert.AreEqual("Hand " + (i + 1), snap.Staff[i].DisplayName);
            }
            Assert.AreEqual("Daily wages: $72 · 8 staff", snap.WageLine, "4 botanists * 10 + 4 handlers * 8");
            ClipboardSiteRow grow = Site(snap, GrowSite);
            Assert.AreEqual(8, grow.StaffCount);
            Assert.AreEqual(4, grow.BotanistCount);
            Assert.AreEqual(4, grow.HandlerCount);
        }

        [Test]
        public void Build_EmptyStaff_HasEmptyLineAndZeroWages()
        {
            StaffClipboardSnapshot snap = Snap(Owned());
            Assert.AreEqual(0, snap.Staff.Length);
            Assert.AreEqual(0, snap.ActiveStaffCount);
            Assert.AreEqual("Daily wages: $0 · 0 staff", snap.WageLine);
            Assert.AreEqual(StaffClipboardFormat.EmptyStaffLine, snap.EmptyStaffLine);
            Assert.AreEqual(StaffClipboardFormat.NoBottlenecksLine, snap.NoBottlenecksLine);
            Assert.AreEqual(StaffClipboardFormat.BottlenecksHeaderText, snap.BottlenecksHeader);
            Assert.AreEqual(StaffClipboardFormat.Hint, snap.Hint);
        }

        private static BusinessState BusinessOf(GameManager gm, string siteId)
        {
            CityState city;
            BusinessState b = gm.State.FindBusiness(siteId, out city);
            Assert.IsNotNull(b, "business " + siteId);
            return b;
        }
    }
}
#endif
