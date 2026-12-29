using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using NUnit.Framework;
using Underlord.Core;
using Underlord.Core.Minigames;
using Underlord.UI;

namespace Underlord.WarRoomVerifier
{
    /// <summary>
    /// Offline verification for the War Room screens runtime (L5-L7, hud-spec section 21):
    ///   1. runs the EditMode format fixture Tests/EditMode/WarRoomFormatTests.cs (NUnit shim);
    ///   2. drives a REAL GameManager through the War Room flow — NewGame roster/pillars/quests/
    ///      market seed, hire lieutenant -> pay (incl. refusal) -> dismiss, bribe a civic pillar
    ///      (cooldown + friendly), dispatch a convoy -> arrival, crisis tick -> resolve -> invalid
    ///      choice, claim a quest -> next step active — and formats every screen line from the
    ///      real state through WarRoomFormat.
    /// Engine-free (no UnityEngine): dotnet run --project game/Tools/WarRoomVerifier
    /// </summary>
    public static class Program
    {
        private static int _passed;
        private static int _failed;
        private static readonly List<string> _failures = new List<string>();

        private static void Check(bool condition, string name, string detail = "")
        {
            if (condition) { _passed++; return; }
            _failed++;
            _failures.Add(name + (detail.Length > 0 ? " [" + detail + "]" : ""));
            Console.WriteLine("  FAIL " + name + (detail.Length > 0 ? " [" + detail + "]" : ""));
        }

        private static void CheckEq(string actual, string expected, string name)
        {
            Check(actual == expected, name, "actual='" + actual + "' expected='" + expected + "'");
        }

        private static void CheckEq(int actual, int expected, string name)
        {
            Check(actual == expected, name, "actual=" + actual + " expected=" + expected);
        }

        private static void CheckEq(long actual, long expected, string name)
        {
            Check(actual == expected, name, "actual=" + actual + " expected=" + expected);
        }

        private static void CheckEq(float actual, float expected, float tolerance, string name)
        {
            Check(Math.Abs(actual - expected) <= tolerance, name, "actual=" + actual + " expected=" + expected);
        }

        public static int Main()
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;

            // 1) the EditMode fixture, exactly as Unity's Test Runner would run it
            RunFixture(typeof(Underlord.Core.Tests.WarRoomFormatTests));
            // 2) real Core-backed flow through the War Room formatter
            Run("Core flow", CoreFlow);
            // 3) the L8-L10 screens format fixture (hud-spec section 23)
            RunFixture(typeof(Underlord.Core.Tests.SyndicateFormatTests));
            // 3b) the character-select format fixture (the 20 playable characters)
            RunFixture(typeof(Underlord.Core.Tests.CharacterSelectFormatTests));
            // 3c) the Wave B phone tab strip formatter fixture
            RunFixture(typeof(Underlord.Core.Tests.PhoneTabsFormatTests));
            // 3d) the Esc pause menu formatter fixture
            RunFixture(typeof(Underlord.Core.Tests.PauseMenuFormatTests));
            // 3e) the corridor map / city view formatter fixture
            RunFixture(typeof(Underlord.Core.Tests.MapScreenFormatTests));
            // 3f) the four-phase UI screen stack core fixture (layer policy table + stack model)
            RunFixture(typeof(Underlord.Core.Tests.UIScreenStackTests));
            // 3g) the Phase 1 Save/Load + title menu formatters
            RunFixture(typeof(Underlord.Core.Tests.SaveLoadFormatTests));
            RunFixture(typeof(Underlord.Core.Tests.TitleFormatTests));
            // 3h) the Phase 2 vendor counter formatter (bulk selector, capacity, feedback)
            RunFixture(typeof(Underlord.Core.Tests.VendorScreenFormatTests));
            // T-56 confirm popup copy, T-04 HUD law-status chip, T-52 The Reading council copy
            RunFixture(typeof(Underlord.Core.Tests.ConfirmFormatTests));
            RunFixture(typeof(Underlord.Core.Tests.LawStatusFormatTests));
            RunFixture(typeof(Underlord.Core.Tests.ReadingFormatTests));
            // HUD minimap layout / projection / markers / legend copy (MinimapFormat)
            RunFixture(typeof(Underlord.Core.Tests.MinimapFormatTests));
            // Inventory screen ("DUFFEL BAG") copy / rows / detail / slot grid (InventoryFormat)
            RunFixture(typeof(Underlord.Core.Tests.InventoryFormatTests));
            // Camera feel (sprint FOV factor, decaying-sine impulses, interact pulse, landing dip) + SkyboxBlend weights
            RunFixture(typeof(Underlord.Core.Tests.CameraFeelTests));
            // Wave 4: crosshair / reticle interaction pulse maths (CrosshairFormat) + ambient pumpjack nod rules (AmbientPumpjackRules)
            RunFixture(typeof(Underlord.Core.Tests.AmbientMotionTests));
            // Weather mood (wetness / drizzle / flicker / neon pulse) + MixHandheldSway maths
            RunFixture(typeof(Underlord.Core.Tests.WeatherMoodTests));
            // Away digest personality + pending-crisis decision copy (AwayDigestFormat)
            RunFixture(typeof(Underlord.Core.Tests.AwayDigestFormatTests));
            // Shared panel open-transition math (UiTransitionFormat)
            RunFixture(typeof(Underlord.Core.Tests.UiTransitionFormatTests));
            // AAA HUD counter micro-polish: rolling number, flash fade, heat pulse envelope (HudCounterFormat / HeatPulseFormat)
            RunFixture(typeof(Underlord.Core.Tests.HudCounterTests));
            // AAA Wave 4 HUD polish: screen-edge law vignette + toast slide-in easing (ScreenEdgePulseFormat / ToastSlideFormat)
            RunFixture(typeof(Underlord.Core.Tests.HudPolishTests));
            // Text-overflow guards (engine-free source guards over Scripts/UI; Unity runtime block excluded here)
            RunFixture(typeof(Underlord.Core.Tests.TextOverflowTests));
            // Smooth time progression: WorldTicker sub-tick helpers + live HUD minute clock (HudFormat) + source guards
            RunFixture(typeof(Underlord.Tests.EditMode.TimeProgressionTests));
            // 4) real Core-backed L8-L10 flow (nemesis, sit-down, shells, case file, storylets, endings, finale)
            Run("Syndicate flow", SyndicateFlow);
            // 5) real Core-backed character select flow (20 playable characters: NewGame(characterId), start city, rivals, boons)
            Run("CharacterSelect flow", CharacterSelectFlow);
            // 6) title screen copy (TitleFormat, now Scripts/Gameplay/Economy/TitleFormat.cs; compiled here + by TitleFormatTests)
            Run("Title copy", TitleCopy);

            Console.WriteLine();
            Console.WriteLine("TOTAL " + (_passed + _failed) + " PASSED " + _passed + " FAILED " + _failed);
            if (_failed > 0)
            {
                foreach (string f in _failures) Console.WriteLine(" - " + f);
                return 1;
            }
            return 0;
        }

        private static void Run(string name, Action body)
        {
            int before = _failed;
            try { body(); }
            catch (Exception ex)
            {
                Exception inner = ex is TargetInvocationException && ex.InnerException != null ? ex.InnerException : ex;
                _failed++;
                _failures.Add(name + " threw " + inner.GetType().Name + ": " + inner.Message);
                Console.WriteLine("  EXCEPTION in " + name + ": " + inner);
            }
            Console.WriteLine((_failed == before ? "PASS " : "FAIL ") + name);
        }

        private static void RunFixture(Type fixtureType)
        {
            MethodInfo[] methods = fixtureType.GetMethods(BindingFlags.Instance | BindingFlags.Public);
            int tests = 0;
            foreach (MethodInfo m in methods)
            {
                if (m.GetCustomAttribute<TestAttribute>(true) == null) continue;
                tests++;
                string name = fixtureType.Name + "." + m.Name;
                int before = _failed;
                try
                {
                    object instance = Activator.CreateInstance(fixtureType);
                    m.Invoke(instance, null);
                }
                catch (Exception ex)
                {
                    Exception inner = ex is TargetInvocationException && ex.InnerException != null ? ex.InnerException : ex;
                    _failed++;
                    _failures.Add(name + " threw " + inner.GetType().Name + ": " + inner.Message);
                    Console.WriteLine("  EXCEPTION in " + name + ": " + inner.Message);
                }
                _passed += _failed == before ? 1 : 0;
                Console.WriteLine((_failed == before ? "PASS " : "FAIL ") + name);
            }
            Check(tests >= 14, "EditMode " + fixtureType.Name + " has at least 14 [Test] methods", "tests=" + tests);
            Console.WriteLine("  (" + tests + " format tests)");
        }

        // ================================================================== fixture

        private static BalanceConfig QuietConfig()
        {
            BalanceConfig cfg = new BalanceConfig();
            cfg.rivalExpansionBaseChancePerMille = 0;
            cfg.undercoverChancePerMille = 0;
            return cfg;
        }

        private static WorldCatalog BuildCatalog()
        {
            WorldCatalog c = new WorldCatalog();
            c.cities.Add(new CityData
            {
                id = "ashford", displayName = "Ashford", sceneName = "City_Ashford", unlockLevel = 1, startingFactionId = "reds",
                neighbors = new List<string> { "city_b", "millport" },
                districts = new List<DistrictData>
                {
                    new DistrictData { id = "downtown", displayName = "Downtown", kind = "street" },
                    new DistrictData { id = "industrial", displayName = "Industrial Row", kind = "yard" }
                },
                businessSites = new List<string> { "ashford_hq", "ashford_spur", "ashford_pack_shop", "ashford_grow" }
            });
            c.cities.Add(new CityData
            {
                id = "city_b", displayName = "Red Mesa", sceneName = "", unlockLevel = 1, startingFactionId = "iron_hogs",
                neighbors = new List<string> { "ashford", "millport" },
                districts = new List<DistrictData> { new DistrictData { id = "old_town", displayName = "Old Town", kind = "street" } },
                businessSites = new List<string> { "city_b_hq", "city_b_card_room" }
            });
            c.cities.Add(new CityData
            {
                id = "millport", displayName = "Millport", sceneName = "", unlockLevel = 1, startingFactionId = "",
                neighbors = new List<string> { "ashford", "city_b" },
                districts = new List<DistrictData>(),
                businessSites = new List<string> { "millport_hq", "millport_chop_shop" }
            });
            c.factions.Add(new FactionData { id = "reds", displayName = "Reds", color = new ColorRGBA(0.8f, 0.2f, 0.2f, 1f), startingCityId = "ashford" });
            c.factions.Add(new FactionData { id = "iron_hogs", displayName = "Iron Hogs MC", color = new ColorRGBA(0.3f, 0.3f, 0.3f, 1f), startingCityId = "city_b" });

            c.products.Add(new ProductData { id = "herb", displayName = "Heartland Green", baseCost = 8, baseValue = 24, maxIngredients = 2, harvestQuality = true, scheme = MoneyScheme.Bud });
            c.products.Add(new ProductData { id = "packs", displayName = "Sealed Packs", baseCost = 8, baseValue = 20, maxIngredients = 0, harvestQuality = true, scheme = MoneyScheme.PackOpening });
            c.products.Add(new ProductData { id = "parts", displayName = "Hot Parts", baseCost = 8, baseValue = 46, maxIngredients = 2, harvestQuality = true, scheme = MoneyScheme.Contraband });

            c.businesses.Add(new BusinessData { id = "rusty_spur", displayName = "The Rusty Spur", kind = "dive_bar", askPrice = 300, launderPerDay = 250, perkId = "perk_happy_hour", perkValue = 1f });
            c.businesses.Add(new BusinessData { id = "card_room", displayName = "Card Room", kind = "card_room", askPrice = 400, perkId = "perk_house_edge", perkValue = 2f });
            c.businesses.Add(new BusinessData { id = "pack_shop", displayName = "Pack & Card Shop", kind = "pack_shop", askPrice = 220, perkId = "perk_rare_pulls", perkValue = 1f });
            c.businesses.Add(new BusinessData { id = "grow_op", displayName = "Back-Room Grow", kind = "grow_op", askPrice = 220, perkId = "perk_green_thumb", perkValue = 0.05f, hasLab = true });
            c.businesses.Add(new BusinessData { id = "chop_shop", displayName = "Chop Shop", kind = "chop_shop", askPrice = 480, perkId = "perk_clean_titles", perkValue = 1f, hasLab = true });
            c.businesses.Add(new BusinessData { id = "motel", displayName = "No-Tell Motel", kind = "motel_hq", askPrice = 0, perkId = "perk_no_tell", perkValue = 0.2f });
            c.businesses.Add(new BusinessData { id = "hardware", displayName = "Hardware Store", kind = "hardware", askPrice = 0, perkId = "perk_bulk_supply", perkValue = 0.1f });
            c.businesses.Add(new BusinessData { id = "protection", displayName = "Protection Office", kind = "protection", askPrice = 350, perkId = "perk_squeeze", perkValue = 1f });
            c.businesses.Add(new BusinessData { id = "vape_kiosk", displayName = "Vape Kiosk", kind = "vape_kiosk", askPrice = 260, perkId = "perk_smooth_pull", perkValue = 1f });
            c.businesses.Add(new BusinessData { id = "club", displayName = "VIP Lounge", kind = "club", askPrice = 600, perkId = "perk_velvet_rope", perkValue = 100f });

            c.sites.Add(new BusinessSiteData { siteId = "ashford_hq", cityId = "ashford", kind = "motel_hq", incomePerTick = 5, integrityMax = 100, isHQ = true, districtId = "downtown", sceneBindingId = "ashford_hq" });
            c.sites.Add(new BusinessSiteData { siteId = "ashford_spur", cityId = "ashford", kind = "dive_bar", incomePerTick = 10, integrityMax = 100, districtId = "downtown" });
            c.sites.Add(new BusinessSiteData { siteId = "ashford_pack_shop", cityId = "ashford", kind = "pack_shop", incomePerTick = 14, integrityMax = 100, districtId = "downtown" });
            c.sites.Add(new BusinessSiteData { siteId = "ashford_grow", cityId = "ashford", kind = "grow_op", incomePerTick = 14, integrityMax = 100, districtId = "industrial" });
            c.sites.Add(new BusinessSiteData { siteId = "city_b_hq", cityId = "city_b", kind = "motel_hq", incomePerTick = 5, integrityMax = 100, isHQ = true, districtId = "old_town" });
            c.sites.Add(new BusinessSiteData { siteId = "city_b_card_room", cityId = "city_b", kind = "card_room", incomePerTick = 18, integrityMax = 100, districtId = "old_town" });
            c.sites.Add(new BusinessSiteData { siteId = "millport_hq", cityId = "millport", kind = "motel_hq", incomePerTick = 5, integrityMax = 100, isHQ = true });
            c.sites.Add(new BusinessSiteData { siteId = "millport_chop_shop", cityId = "millport", kind = "chop_shop", incomePerTick = 4, integrityMax = 100 });

            // ashford <-> city_b: a weigh station on the route (risk 0.05 + 0.10 = Low / 0.15)
            c.routes.Add(new RouteData { fromCityId = "ashford", toCityId = "city_b", travelTicks = 2, baseInterdictionRisk = 0.05f, weighStations = new List<string> { "Route 9 Weigh Station" } });
            c.routes.Add(new RouteData { fromCityId = "city_b", toCityId = "ashford", travelTicks = 2, baseInterdictionRisk = 0.05f, weighStations = new List<string> { "Route 9 Weigh Station" } });
            // ashford <-> millport: clean route (no risk, no weigh station) so arrival is deterministic
            c.routes.Add(new RouteData { fromCityId = "ashford", toCityId = "millport", travelTicks = 2 });
            c.routes.Add(new RouteData { fromCityId = "millport", toCityId = "ashford", travelTicks = 2 });

            c.crises.Add(new CrisisData
            {
                id = "crisis_01", title = "The Missing Skid",
                description = "A pallet of Clone Cuttings vanished between the truck and the grow room; the driver swears it was strapped down.",
                choiceAText = "[Pay the bond]", choiceBText = "[Squeeze the dock]",
                choiceA = new CrisisEffect { cleanCash = -150, morale = 1 },
                choiceB = new CrisisEffect { heat = 5, morale = -4, unitLoss = 4 }
            });
            c.crises.Add(new CrisisData
            {
                id = "crisis_02", title = "The Talkative Regular",
                description = "A regular at the Spur has started asking who signs the paychecks.",
                choiceAText = "[Comp the tab]", choiceBText = "[Lean on him]",
                choiceA = new CrisisEffect { dirtyCash = -40, heat = -5, auditHeat = -3 },
                choiceB = new CrisisEffect { heat = 8, auditHeat = 5, morale = -2 }
            });
            c.crises.Add(new CrisisData
            {
                id = "crisis_03", title = "The Surprise Inspection",
                description = "A county inspector is at the grow-room door with a clipboard.",
                choiceAText = "[Slide a donation]", choiceBText = "[Show the paperwork]",
                choiceA = new CrisisEffect { cleanCash = -120, auditHeat = 2 },
                choiceB = new CrisisEffect { auditHeat = 8, heat = 3 }
            });
            return c;
        }

        // ================================================================== real Core-backed flow

        private static void CoreFlow()
        {
            GameEvents.Reset();
            BalanceConfig cfg = QuietConfig();
            WorldCatalog catalog = BuildCatalog();
            GameManager gm = new GameManager(cfg, catalog);
            gm.NewGame();

            // ---- NewGame: what the six War Room pages read
            CheckEq(gm.Lieutenants.Count, 26, "NewGame: 26 lieutenants on the roster");
            CheckEq(gm.ActiveLieutenantCount(), 0, "NewGame: no active lieutenants");
            CheckEq(gm.LieutenantWagesDue(), 0, "NewGame: no wages due");
            int questDefs = QuestRules.Definitions(catalog).Count;
            CheckEq(gm.Quests.Count, questDefs, "NewGame: one quest state per QuestRules definition");
            int redsSteps = 0;
            {
                List<QuestDef> allDefs = QuestRules.Definitions(catalog);
                for (int i = 0; i < allDefs.Count; i++) if (allDefs[i].FactionId == "reds") redsSteps++;
            }
            CheckEq(redsSteps, 4, "Reds has 4 questline steps (q_reds_1..4)");
            CheckEq(gm.PendingCrisisId, "", "NewGame: no pending crisis");
            Check(gm.Convoys != null && gm.Convoys.Count == 0, "NewGame: no convoys");
            CityState ashford = gm.State.FindCity("ashford");
            CheckEq(ashford.pillars.Count, 4, "NewGame: 4 civic pillars in Ashford");
            CheckEq(ashford.marketDemand.Count, 3, "NewGame: market demand seeded for every product");
            CheckEq(gm.State.tickIndex, 7L, "NewGame: tick 7 (Day 1 07:00)");
            CheckEq(WarRoomFormat.LieutenantHeader(26, gm.Lieutenants.Count, 1, WarRoomFormat.PageCount(gm.Lieutenants.Count, WarRoomFormat.LtMaxRows)),
                "26 lieutenants · 26 unassigned · page 1 / 4", "lieutenants header from the real roster");
            CheckEq(WarRoomFormat.QuestFactionHeader("Reds", 0, 4), "Reds — 0 of 4 done", "quests header (Reds)");

            // ---- 1) LIEUTENANTS: hire -> pay -> refusal -> dismiss (GameManager.TryHireLieutenant / TryPayLieutenant / TryDismissLieutenant)
            LieutenantState lt = gm.FindLieutenant("lt_01");
            Check(lt != null, "lt_01 exists in the roster");
            CheckEq(lt.archetypeId, LieutenantArchetypes.Bookkeeper, "lt_01 is a bookkeeper (roster round-robin order)");
            CheckEq(lt.status, LieutenantStatuses.Unassigned, "lt_01 starts unassigned");
            string nameLine = WarRoomFormat.LieutenantNameLine(lt.name, lt.archetypeId);
            Check(nameLine.EndsWith(" · Bookkeeper", StringComparison.Ordinal), "row name line ends with ' · Bookkeeper'", nameLine);
            CheckEq(WarRoomFormat.LieutenantCityLine("", ""), "Unassigned", "unassigned row city line");
            CheckEq(WarRoomFormat.LieutenantStatusWord(lt.status, lt.loyalty), "Unassigned", "unassigned state word");
            CheckEq(WarRoomFormat.LieutenantStatsLine(lt.morale, lt.loyalty, lt.grudge), "Morale 60 · Loyalty 60 · Grudge 0", "fresh stats line");
            CheckEq(WarRoomFormat.LieutenantWageLine(lt.wagePerDay), "$40/day", "bookkeeper wage line ($40/day)");

            CoreResult r = gm.TryHireLieutenant("lt_01", "ashford");
            Check(r.success, "TryHireLieutenant(lt_01, ashford)", r.error);
            CheckEq(lt.cityId, "ashford", "lt_01 assigned to ashford");
            CheckEq(lt.status, LieutenantStatuses.Active, "lt_01 active");
            CheckEq(gm.ActiveLieutenantCount(), 1, "ActiveLieutenantCount 1");
            CheckEq(WarRoomFormat.LieutenantStatusWord(lt.status, lt.loyalty), "Devoted", "active at 60 loyalty -> Devoted");
            CheckEq(WarRoomFormat.LieutenantCityLine("Ashford", ""), "Ashford", "assigned row city line");
            CheckEq(WarRoomFormat.LieutenantActionLine(lt.status, lt.wagePerDay, "Ashford", false, lt.name), "[P] Pay $40 clean · [X] dismiss", "active action line");
            CheckEq(WarRoomFormat.BetrayalRiskLine(lt.name, true, lt.loyalty), "", "no betrayal banner at loyalty 60");

            int cleanBeforePay = gm.State.player.cleanCash;
            r = gm.TryPayLieutenant("lt_01");
            Check(r.success, "TryPayLieutenant(lt_01)", r.error);
            CheckEq(lt.morale, 62, "paid: morale 60 -> 62");
            CheckEq(lt.loyalty, 61, "paid: loyalty 60 -> 61");
            CheckEq(gm.State.player.cleanCash, cleanBeforePay - 40, "paid: clean cash -$40");
            CheckEq(WarRoomFormat.LieutenantSummaryLine(lt.wagePerDay, lt.morale, lt.loyalty, lt.grudge), "Wage $40 · Morale 62 · Loyalty 61 · Grudge 0", "summary line after pay");

            int toPoor = gm.State.player.cleanCash - 8;
            gm.AddCleanCash(-toPoor); // leave $8 clean
            r = gm.TryPayLieutenant("lt_01");
            Check(!r.success, "TryPayLieutenant with $8 clean fails");
            CheckEq(WarRoomFormat.ErrorLine(r.error), "Not enough clean cash — need $40, have $8.", "pay refusal formatted as the hud-spec error line");
            gm.AddCleanCash(100);

            r = gm.TryDismissLieutenant("lt_01");
            Check(r.success, "TryDismissLieutenant(lt_01)", r.error);
            CheckEq(lt.status, LieutenantStatuses.Unassigned, "dismissed: unassigned again");
            CheckEq(lt.cityId, "", "dismissed: city cleared");
            r = gm.TryDismissLieutenant("lt_01");
            Check(!r.success, "dismissing an unassigned lieutenant fails");
            CheckEq(WarRoomFormat.ErrorLine(r.error), "Not active: 'lt_01'.", "dismiss refusal formatted");

            // ---- 2) FRONTS + CIVIC: buy the Spur (laundering front, perk_happy_hour) -> bribe the sheriff
            gm.AddDirtyCash(300);
            r = gm.TryBuyBusiness("ashford_spur");
            Check(r.success, "TryBuyBusiness(ashford_spur)", r.error);
            float perkValue;
            Check(FrontPerkRules.HasPerkAnywhere(gm.State, FrontPerkRules.HappyHour, catalog, out perkValue), "owning the Spur activates perk_happy_hour");
            Check(!FrontPerkRules.HasPerkAnywhere(gm.State, FrontPerkRules.GreenThumb, catalog, out perkValue), "perk_green_thumb still locked");
            CheckEq(WarRoomFormat.FrontRowLine("The Rusty Spur", "perk_happy_hour", true), "The Rusty Spur — Active · Happy Hour · +1 income/tick per owned site", "active frontier row line");
            CheckEq(WarRoomFormat.FrontRowLine("Card Room", "perk_house_edge", false), "Card Room — Locked", "locked frontier row line");
            CheckEq(WarRoomFormat.FrontDetailLine("perk_house_edge", false, "Card Room"), "Locked — own a Card Room", "locked frontier detail line");
            int activePerks = 0;
            for (int i = 0; i < WarRoomFormat.PerkOrder.Length; i++)
            {
                if (FrontPerkRules.HasPerkAnywhere(gm.State, WarRoomFormat.PerkOrder[i], catalog, out perkValue)) activePerks++;
            }
            Check(activePerks >= 1, "at least one front perk active after buying the Spur", "active=" + activePerks);
            CheckEq(WarRoomFormat.FrontHeader(activePerks, WarRoomFormat.PerkOrder.Length), "Fronts & perks · " + activePerks.ToString(CultureInfo.InvariantCulture) + " of 10 active", "fronts header from real state");

            gm.AddDirtyCash(300); // dirty 300
            CoreResult bribe = gm.TryBribePillar("ashford", PillarIds.Sheriff);
            Check(bribe.success, "TryBribePillar(ashford, sheriff)", bribe.error);
            PillarState sheriff = gm.GetPillar("ashford", PillarIds.Sheriff);
            Check(sheriff != null, "GetPillar(ashford, sheriff)");
            CheckEq(sheriff.favor, 25, "sheriff favor 25 after one bribe");
            CheckEq(WarRoomFormat.PillarRowLine(PillarIds.Sheriff, sheriff.favor), "Sheriff · Listening", "sheriff row line at 25");
            CheckEq(WarRoomFormat.PillarFavorLine(sheriff.favor), "Favor 25 / 50", "sheriff favor line");
            Check(!CivicRules.FavorActive(ashford, PillarIds.Sheriff, cfg), "sheriff not friendly at 25");
            CoreResult blocked = gm.TryBribePillar("ashford", PillarIds.Sheriff);
            Check(!blocked.success, "cooldown blocks an immediate second bribe");
            CheckEq(WarRoomFormat.ErrorLine(blocked.error), "Cooldown: 24 ticks left.", "cooldown refusal formatted");

            gm.AdvanceTicks(24); // cooldown elapses (tick 7 -> 31, crosses the Day 2 rollover at tick 24)
            CheckEq(gm.State.tickIndex, 31L, "tick 31 after advancing the cooldown");
            gm.AddDirtyCash(100); // the rollover laundered the dirty cash away
            bribe = gm.TryBribePillar("ashford", PillarIds.Sheriff);
            Check(bribe.success, "second bribe after the cooldown", bribe.error);
            CheckEq(sheriff.favor, 50, "sheriff favor 50 after the second bribe");
            Check(CivicRules.FavorActive(ashford, PillarIds.Sheriff, cfg), "sheriff friendly at favor 50");
            CheckEq(WarRoomFormat.PillarRowLine(PillarIds.Sheriff, sheriff.favor), "Sheriff · In your pocket", "sheriff row line at 50");
            CheckEq(WarRoomFormat.PillarPocketLine(PillarIds.Sheriff), "The Sheriff is already in your pocket.", "pocket line once friendly");
            Check(CivicRules.HeatDecayBonus(ashford, cfg) > 0, "sheriff favor gives the Heat decay bonus");

            // ---- 3) CONVOYS: route risk formatting, then a clean dispatch -> arrival
            float cityBRisk = ConvoyRules.RouteRisk(catalog, cfg, "ashford", "city_b");
            CheckEq(cityBRisk, 0.15f, 1e-4f, "ashford <-> city_b route risk 0.15 (0.05 base + 1 weigh station)");
            CheckEq(WarRoomFormat.ConvoyRiskWord(cityBRisk), "Low", "0.15 risk reads Low");
            CheckEq(WarRoomFormat.ConvoyRowLine("Ashford", "Red Mesa", "Sealed Packs", 6, 2, cityBRisk, ConvoyStatuses.EnRoute),
                "Ashford → Red Mesa · Sealed Packs ×6 · ETA 2 ticks · Risk Low · On the road", "convoy row line from real route data");

            r = gm.TryBuyBusiness("millport_hq");
            Check(r.success, "TryBuyBusiness(millport_hq) (free HQ site)", r.error);
            gm.AddDirtyCash(300);
            r = gm.TryBuyBusiness("ashford_pack_shop");
            Check(r.success, "TryBuyBusiness(ashford_pack_shop)", r.error);

            // Fixture: the ashford crate holds 6 Sealed Packs (normally produced by a scheme station).
            BottleStocks.Add(gm.State.FindCity("ashford").crate, "packs", 100, 6);
            r = gm.TryDispatchConvoy("ashford", "millport", "packs", 6);
            Check(r.success, "TryDispatchConvoy(ashford -> millport, packs x6)", r.error);
            CheckEq(gm.Convoys.Count, 1, "one convoy on the board");
            ConvoyState convoy = gm.Convoys[0];
            CheckEq(convoy.status, ConvoyStatuses.EnRoute, "convoy en_route");
            CheckEq(convoy.units, 6, "convoy carries 6 units");
            CheckEq(convoy.arriveTick - gm.State.tickIndex, 2L, "convoy ETA 2 ticks (RouteData.travelTicks)");
            CheckEq(WarRoomFormat.ConvoyRowLine("Ashford", "Millport", "Sealed Packs", convoy.units, (int)(convoy.arriveTick - gm.State.tickIndex), 0f, convoy.status),
                "Ashford → Millport · Sealed Packs ×6 · ETA 2 ticks · Risk Low · On the road", "en-route row line");
            gm.AdvanceTicks(2);
            CheckEq(convoy.status, ConvoyStatuses.Arrived, "convoy arrived after 2 ticks");
            CheckEq(ConvoyRules.UnitsOf(gm.State.FindCity("millport").crate, "packs"), 6, "6 packs delivered to the Millport crate");
            CheckEq(WarRoomFormat.ConvoyRowLine("Ashford", "Millport", "Sealed Packs", convoy.units, 0, 0f, convoy.status),
                "Ashford → Millport · Sealed Packs ×6 · Arrived · Risk Low · Arrived", "arrived row line (ETA reads Arrived)");

            // ---- 4) MARKET: no scheme front -> steady; after owning a scheme front the day rollover moves demand
            CheckEq(gm.MarketModifier("ashford", "herb"), 1f, 1e-5f, "market stays 1.0 while no scheme front is owned");
            CheckEq(WarRoomFormat.MarketRowLine("Heartland Green", gm.MarketModifier("ashford", "herb")), "Heartland Green — steady", "steady market row");
            CheckEq(WarRoomFormat.MarketHeader("Ashford"), "Market · Ashford", "market header");
            // own ashford_pack_shop already (scheme PackOpening) -> advance to the next day rollover (tick 48)
            long toRollover = 48L - gm.State.tickIndex;
            gm.AdvanceTicks((int)toRollover);
            CheckEq(gm.State.tickIndex, 48L, "tick 48 after the market rollover");
            for (int i = 0; i < catalog.products.Count; i++)
            {
                ProductData product = catalog.products[i];
                float modifier = gm.MarketModifier("ashford", product.id);
                Check(modifier >= 0.75f - 1e-5f && modifier <= 1.30f + 1e-5f, "market modifier in [0.75, 1.30] for " + product.id, "m=" + modifier);
                CheckEq(modifier, MarketRules.ModifierFor(gm.State.FindCity("ashford"), product.id), 1e-6f, "gm.MarketModifier == MarketRules.ModifierFor (" + product.id + ")");
                string line = WarRoomFormat.MarketRowLine(product.displayName, modifier);
                string word = WarRoomFormat.DemandWord(modifier);
                Check(line.StartsWith(product.displayName + " ", StringComparison.Ordinal), "market row line starts with the product name", line);
                Check(line.IndexOf(word, StringComparison.Ordinal) > 0, "market row line carries the direction word (" + word + ")", line);
            }

            // ---- 5) CRISIS: the 5-day crisis tick lands a pending crisis -> resolve -> invalid / empty refusals
            long toCrisis = 96L - gm.State.tickIndex;
            gm.AdvanceTicks((int)toCrisis);
            CheckEq(gm.State.tickIndex, 96L, "tick 96 (Day 5 rollover) reached");
            string pending = gm.PendingCrisisId;
            Check(!string.IsNullOrEmpty(pending), "tick 96 sets a pending crisis");
            CrisisData crisis = catalog.FindCrisis(pending);
            Check(crisis != null, "pending crisis resolves in the catalog", pending);
            CheckEq(WarRoomFormat.CrisisTitle(crisis.title, crisis.id), "CRISIS · " + crisis.title, "crisis modal title");
            Check(crisis.description != null && crisis.description.Length > 10, "crisis setup text present");
            string choiceA = WarRoomFormat.CrisisChoiceLine(crisis.choiceAText,
                crisis.choiceA.cleanCash, crisis.choiceA.dirtyCash, crisis.choiceA.heat, crisis.choiceA.auditHeat, crisis.choiceA.morale, crisis.choiceA.siteIntegrity, crisis.choiceA.unitLoss);
            string choiceB = WarRoomFormat.CrisisChoiceLine(crisis.choiceBText,
                crisis.choiceB.cleanCash, crisis.choiceB.dirtyCash, crisis.choiceB.heat, crisis.choiceB.auditHeat, crisis.choiceB.morale, crisis.choiceB.siteIntegrity, crisis.choiceB.unitLoss);
            Check(choiceA.StartsWith(crisis.choiceAText, StringComparison.Ordinal) && choiceA.IndexOf("clean", StringComparison.Ordinal) >= 0 || choiceA.IndexOf("Heat", StringComparison.Ordinal) >= 0 || choiceA.IndexOf("units", StringComparison.Ordinal) >= 0,
                "choice A line carries its stakes", choiceA);
            Check(choiceB.StartsWith(crisis.choiceBText, StringComparison.Ordinal), "choice B line starts with the choice label", choiceB);
            int cleanBeforeCrisis = gm.State.player.cleanCash;
            r = gm.ResolveCrisis(0);
            Check(r.success, "ResolveCrisis(0)", r.error);
            CheckEq(gm.PendingCrisisId, "", "ResolveCrisis clears the pending crisis");
            r = gm.ResolveCrisis(0);
            Check(!r.success, "ResolveCrisis with nothing pending fails");
            CheckEq(WarRoomFormat.ErrorLine(r.error), "No crisis pending.", "empty-crisis refusal formatted");
            // fixture-drive the Core rule to stage another crisis and try an invalid choice
            CrisisData staged = CrisisRules.Tick(gm.State, cfg, catalog, 216L); // Day 10 rollover (day % 5 == 0)
            Check(staged != null && gm.PendingCrisisId == staged.id, "CrisisRules.Tick stages a second crisis");
            r = gm.ResolveCrisis(5);
            Check(!r.success, "ResolveCrisis(5) is refused");
            CheckEq(WarRoomFormat.ErrorLine(r.error), "Choice must be 0 or 1.", "invalid choice formatted");
            r = gm.ResolveCrisis(1);
            Check(r.success, "ResolveCrisis(1) resolves the staged crisis", r.error);
            CheckEq(gm.PendingCrisisId, "", "no crisis pending after the second resolution");

            // ---- 6) QUESTS: claim the first quest (own 2 sites), next step unlocks, refusals
            QuestState q1 = QuestRules.Find(gm.State.player.quests, "q_reds_1");
            QuestDef d1 = QuestRules.FindDef(catalog, "q_reds_1");
            Check(q1 != null && d1 != null, "q_reds_1 state + definition exist");
            Check(d1.FactionId == "reds" && d1.Step == 1, "q_reds_1 is the first Reds step");
            Check(QuestRules.Progress(gm.State, d1) >= d1.Target, "own >= 2 sites (own_sites progress reaches the target)", "progress=" + QuestRules.Progress(gm.State, d1));
            CheckEq(WarRoomFormat.QuestRowLine("active", d1.Title), "Active · " + d1.Title, "quest row line from the Core definition");
            Check(WarRoomFormat.QuestRewardLine(d1.RewardCleanCash, d1.RewardDirtyCash, d1.RewardRespect, d1.RewardHeatRelief, d1.RewardAuditRelief).StartsWith("Reward: ", StringComparison.Ordinal), "quest reward line");
            int respectBefore = gm.State.player.respect;
            r = gm.TryClaimQuest("q_reds_1");
            Check(r.success, "TryClaimQuest(q_reds_1)", r.error);
            CheckEq(q1.state, QuestStates.Claimed, "q_reds_1 claimed");
            CheckEq(gm.State.player.respect, respectBefore + d1.RewardRespect, "claim paid Respect");
            QuestState q2 = QuestRules.Find(gm.State.player.quests, "q_reds_2");
            Check(q2 != null && q2.state == QuestStates.Active, "claiming q_reds_1 unlocks q_reds_2 (active)");
            CheckEq(WarRoomFormat.QuestStateWord(q1.state), "Done", "claimed quest state word Done");
            r = gm.TryClaimQuest("q_reds_1");
            Check(!r.success, "claiming q_reds_1 twice fails");
            CheckEq(WarRoomFormat.ErrorLine(r.error), "Already claimed: 'q_reds_1'.", "already-claimed refusal formatted");
            r = gm.TryClaimQuest("q_reds_3");
            Check(!r.success, "claiming the locked q_reds_3 fails");
            CheckEq(WarRoomFormat.ErrorLine(r.error), "Quest not complete: 'q_reds_3'.", "not-complete refusal formatted");
            QuestDef d2 = QuestRules.FindDef(catalog, "q_reds_2");
            Check(d2 != null, "q_reds_2 definition exists");
            string detail = WarRoomFormat.QuestDetailLine(q2.state, d2.Detail, QuestRules.Progress(gm.State, d2), q2.target,
                d2.RewardCleanCash, d2.RewardDirtyCash, d2.RewardRespect, d2.RewardHeatRelief, d2.RewardAuditRelief);
            Check(detail.IndexOf("Progress ", StringComparison.Ordinal) >= 0 && detail.IndexOf("Reward: ", StringComparison.Ordinal) >= 0, "active quest detail carries progress + reward", detail);
            int doneReds = 0;
            for (int i = 0; i < 4; i++)
            {
                QuestState qi = QuestRules.Find(gm.State.player.quests, "q_reds_" + (i + 1));
                if (qi != null && (qi.state == QuestStates.Completed || qi.state == QuestStates.Claimed)) doneReds++;
            }
            Check(doneReds >= 1, "Reds done count >= 1 for the faction header", "done=" + doneReds);
            CheckEq(WarRoomFormat.QuestFactionHeader("Reds", doneReds, 4), "Reds — " + doneReds.ToString(CultureInfo.InvariantCulture) + " of 4 done", "quests header from real state");

            // ---- 7) lieutenants again: active within the real API at the end state (hire lt_02, enforcer)
            gm.AddCleanCash(200);
            r = gm.TryHireLieutenant("lt_02", "ashford");
            Check(r.success, "TryHireLieutenant(lt_02, ashford)", r.error);
            LieutenantState lt2 = gm.FindLieutenant("lt_02");
            CheckEq(lt2.archetypeId, LieutenantArchetypes.Enforcer, "lt_02 is an enforcer");
            CheckEq(WarRoomFormat.LieutenantNameLine(lt2.name, lt2.archetypeId), lt2.name + " · Enforcer", "enforcer name line");
            CheckEq(WarRoomFormat.LieutenantWageLine(lt2.wagePerDay), "$45/day", "enforcer wage line ($45/day)");
            CheckEq(WarRoomFormat.LieutenantHeader(26, 25, 1, 4), "26 lieutenants · 25 unassigned · page 1 / 4", "header with 1 active / 25 unassigned");
        }
        // ================================================================== L8-L10 syndicate flow (hud-spec section 23)

        private static WorldCatalog BuildSyndicateCatalog()
        {
            WorldCatalog c = BuildCatalog();
            // 4th city: the last city on the unlock-level ladder (New York, level 8) with its free HQ site.
            c.cities.Add(new CityData
            {
                id = "new_york", displayName = "New York", sceneName = "", unlockLevel = 8, startingFactionId = "reds",
                neighbors = new List<string> { "city_b" },
                districts = new List<DistrictData> { new DistrictData { id = "midtown", displayName = "Midtown", kind = "street" } },
                businessSites = new List<string> { "new_york_hq" }
            });
            c.sites.Add(new BusinessSiteData { siteId = "new_york_hq", cityId = "new_york", kind = "motel_hq", incomePerTick = 5, integrityMax = 100, isHQ = true, districtId = "midtown" });

            // Nemeses nem_01..nem_06 in the landed Core order (archetypes / traits / seats).
            c.nemeses.Add(new NemesisData { id = "nem_01", archetypeId = "kingpin", traitId = "skimmer", displayName = "Don Marchetti", homeCityId = "ashford", description = "The Ashford kingpin who counts the till before the sun is up." });
            c.nemeses.Add(new NemesisData { id = "nem_02", archetypeId = "fixer", traitId = "grudge_keeper", displayName = "Sylvia Vane", homeCityId = "city_b", description = "Brokers everything in Red Mesa and keeps the receipts." });
            c.nemeses.Add(new NemesisData { id = "nem_03", archetypeId = "butcher", traitId = "snitch", displayName = "Big Earl", homeCityId = "millport", description = "Runs the Millport docks with a cleaver and a phone call." });
            c.nemeses.Add(new NemesisData { id = "nem_04", archetypeId = "ghost", traitId = "coup_plotter", displayName = "The Ghost", homeCityId = "st_jude", description = "Nobody has seen the Ghost's face and everyone has paid the toll." });
            c.nemeses.Add(new NemesisData { id = "nem_05", archetypeId = "warden", traitId = "kingmaker", displayName = "Warden Kroll", homeCityId = "timberline", description = "Keeps the mountain road and makes other bosses bolder." });
            c.nemeses.Add(new NemesisData { id = "nem_06", archetypeId = "heiress", traitId = "cold_blooded", displayName = "Heiress Calloway", homeCityId = "new_york", description = "Old money in New York with a cold answer for every strike." });

            // Storylets side_01..side_12: never auto-offered in this harness (day>=9999) so the
            // pending id is staged exactly; side_01 and side_05 carry the landed seeder's worldEffects.
            string[] ids = { "side_01", "side_02", "side_03", "side_04", "side_05", "side_06", "side_07", "side_08", "side_09", "side_10", "side_11", "side_12" };
            for (int i = 0; i < ids.Length; i++)
            {
                c.storylets.Add(new StoryletData { id = ids[i], preconditions = new List<string> { "day>=9999" }, cooldownTicks = 48, priority = 10 + i });
            }
            c.storylets[0].worldEffects = new List<string> { "dirty:+80", "alt:respect:+2" };
            c.storylets[4].worldEffects = new List<string> { "dirty:+200", "evidence:ev_09", "alt:respect:+2" };
            return c;
        }

        private static GameManager NewSyndicateGame(out BalanceConfig cfg, out WorldCatalog catalog)
        {
            GameEvents.Reset();
            cfg = QuietConfig();
            catalog = BuildSyndicateCatalog();
            GameManager gm = new GameManager(cfg, catalog);
            gm.NewGame();
            return gm;
        }

        private static void SyndicateFlow()
        {
            BalanceConfig cfg;
            WorldCatalog catalog;
            CoreResult r;

            // ---- 1) NewGame seeds the roster, shells, case file, storylets
            GameManager gm = NewSyndicateGame(out cfg, out catalog);
            CheckEq(gm.Nemeses.Count, 6, "NewGame: 6 nemeses nem_01..nem_06");
            CheckEq(gm.Nemeses[0].id, "nem_01", "nem_01 first");
            CheckEq(gm.Nemeses[0].archetypeId, "kingpin", "nem_01 kingpin");
            CheckEq(gm.Nemeses[0].traitId, "skimmer", "nem_01 skimmer");
            CheckEq(gm.Nemeses[0].displayName, "Don Marchetti", "nem_01 Don Marchetti");
            CheckEq(gm.Nemeses[0].cityId, "ashford", "nem_01 seat ashford");
            CheckEq(gm.Nemeses[0].grudge, 10, "nem_01 start grudge 10");
            CheckEq(gm.Nemeses[0].standing, 0, "nem_01 start standing 0");
            Check(!gm.Nemeses[0].defeated && gm.Nemeses[0].active, "nem_01 active");
            CheckEq(gm.Nemeses[1].archetypeId, "fixer", "nem_02 fixer");
            CheckEq(gm.Nemeses[1].traitId, "grudge_keeper", "nem_02 grudge_keeper");
            CheckEq(gm.Nemeses[2].traitId, "snitch", "nem_03 snitch");
            CheckEq(gm.Nemeses[3].traitId, "coup_plotter", "nem_04 coup_plotter");
            CheckEq(gm.Nemeses[4].traitId, "kingmaker", "nem_05 kingmaker");
            CheckEq(gm.Nemeses[5].traitId, "cold_blooded", "nem_06 cold_blooded");
            CheckEq(NemesisRules.StrikeChancePerMille(gm.Nemeses[0], cfg), 600, "skimmer strike chance 600 per mille");
            CheckEq(NemesisRules.StrikeChancePerMille(gm.Nemeses[5], cfg), 350, "cold_blooded strike chance 350 per mille (600 - 250)");
            CheckEq(SyndicateFormat.NemesisHeader(gm.Nemeses.Count, gm.SitDown.active ? 1 : 0), "Nemeses · 6 bosses · 0 Sit-Down waiting", "nemesis header");
            CheckEq(SyndicateFormat.NemesisRowLine(gm.Nemeses[0].displayName, gm.Nemeses[0].archetypeId, "Ashford", gm.Nemeses[0].traitId, gm.Nemeses[0].grudge, gm.Nemeses[0].coupProgress, cfg.nemesisSkimPercent, SyndicateFormat.NemesisWord(gm.Nemeses[0].defeated, false, gm.Nemeses[0].grudge, gm.Nemeses[0].coupProgress)),
                "Don Marchetti · Kingpin | Ashford · Skimmer · Grudge 10 | Watching | Skim 5%/day · Coup 0% · Snitch low", "nemesis row line from real state");
            CheckEq(gm.Shells.Count, 0, "NewGame: no shells");
            CheckEq(gm.CaseFile.Count, 0, "NewGame: empty case file");
            CheckEq(gm.CaseWeight, 0, "NewGame: case weight 0");
            CheckEq(gm.PendingStoryletId, "", "NewGame: no pending storylet");
            Check(!gm.FinaleComplete, "NewGame: finale not complete");
            Check(!gm.SitDown.active, "NewGame: no sit-down active");
            CheckEq(gm.Catalog.storylets.Count, 12, "catalog: 12 storylets");
            CheckEq(gm.State.player.cleanCash, 50, "NewGame: clean cash $50");
            CheckEq(gm.State.player.dirtyCash, 0, "NewGame: dirty cash $0");
            CheckEq(ShellRules.Count(gm.State), 0, "ShellRules.Count 0");
            CheckEq(CaseFileRules.TotalWeight(gm.State), 0, "CaseFileRules.TotalWeight 0");
            bool isFin1 = QuestRules.IsFinaleDef(QuestRules.FindDef(catalog, "q_finale_1"));
            bool isRed1 = QuestRules.IsFinaleDef(QuestRules.FindDef(catalog, "q_reds_1"));
            Check(isFin1 && !isRed1, "QuestRules.IsFinaleDef: q_finale_1 true, q_reds_1 false");
            CheckEq(QuestRules.FinaleDefs(catalog).Count, 4, "QuestRules.FinaleDefs: 4 finale steps");

            // ---- 2) strike: refusals, cost, deterministic roll, defeat reward / failure grudge
            r = gm.TryStrikeNemesis("nem_01");
            Check(!r.success, "strike with $0 dirty fails");
            CheckEq(WarRoomFormat.ErrorLine(r.error), "Not enough dirty cash — need $150, have $0.", "strike refusal formatted");
            r = gm.TryStrikeNemesis("nem_99");
            Check(!r.success, "strike on unknown nemesis fails");
            CheckEq(WarRoomFormat.ErrorLine(r.error), "Unknown nemesis: 'nem_99'.", "unknown nemesis formatted");
            gm.AddDirtyCash(300);
            int respectBefore = gm.State.player.respect;
            long strikeTick = gm.State.tickIndex;
            bool expectDefeat = DeterministicRng.Create("nem_01", strikeTick, RngSalts.NemesisStrike).NextInt(1000) < 600;
            r = gm.TryStrikeNemesis("nem_01");
            Check(r.success, "TryStrikeNemesis(nem_01) with $300 dirty", r.error);
            CheckEq(gm.Nemeses[0].grudge, 25, "strike: grudge 10 -> 25");
            CheckEq(gm.State.FindCity("ashford").heat, 10, "strike: Ashford Heat +10");
            Check(gm.Nemeses[0].defeated == expectDefeat, "strike: deterministic roll " + (expectDefeat ? "defeats" : "fails") + " at tick " + strikeTick);
            Check(gm.Nemeses[0].active == !expectDefeat, "strike: active mirrors defeat");
            CheckEq(gm.State.player.dirtyCash, expectDefeat ? 450 : 150, "strike: dirty cash after cost 150 (+300 reward on defeat)");
            CheckEq(gm.State.player.respect, expectDefeat ? respectBefore + 10 : respectBefore, "strike: Respect +10 only on a defeat");
            CheckEq(SyndicateFormat.NemesisWord(gm.Nemeses[0].defeated, false, gm.Nemeses[0].grudge, gm.Nemeses[0].coupProgress), expectDefeat ? "Defeated" : "Grudge", "strike: state word from real state");
            if (expectDefeat)
            {
                r = gm.TryStrikeNemesis("nem_01");
                Check(!r.success, "striking a defeated nemesis fails");
                CheckEq(WarRoomFormat.ErrorLine(r.error), "Already defeated: 'nem_01'.", "already-defeated refusal formatted");
            }
            int afterStrikeWeight = gm.CaseWeight;

            // ---- 3) sit-down: walk out -> tribute -> truce -> breakdown (fresh state each)
            gm = NewSyndicateGame(out cfg, out catalog);
            r = gm.TryBeginSitDown("nem_02");
            Check(r.success, "TryBeginSitDown(nem_02)", r.error);
            Check(gm.SitDown.active, "SitDown.active after Begin");
            CheckEq(gm.SitDown.nemesisId, "nem_02", "SitDown.nemesisId");
            CheckEq(gm.SitDown.round, 1, "SitDown.round 1");
            CheckEq(gm.SitDown.playerLeverage, 50, "start leverage 50/50 (player)");
            CheckEq(gm.SitDown.nemesisLeverage, 50, "start leverage 50/50 (nemesis)");
            CheckEq(gm.SitDown.lastOutcome, "begun", "lastOutcome begun");
            CheckEq(SyndicateFormat.NemesisHeader(6, gm.SitDown.active ? 1 : 0), "Nemeses · 6 bosses · 1 Sit-Down waiting", "header counts the active sit-down");
            CheckEq(SyndicateFormat.SitDownTitle(gm.FindNemesis("nem_02").displayName, "Red Mesa"), "Sylvia Vane · Red Mesa", "sit-down title");
            CheckEq(SyndicateFormat.SitDownOpeningLine(gm.FindNemesis("nem_02").archetypeId), "I ran the numbers before you sat down. You're already behind.", "sit-down opening (fixer)");
            CheckEq(SyndicateFormat.SitDownRoundLine(gm.SitDown.round, true, "Sylvia Vane"), "Round 1 — your move", "sit-down round line");
            CheckEq(SyndicateFormat.SitDownYourLeverageLine(gm.SitDown.playerLeverage), "Your leverage ■■■□□ 50", "sit-down player leverage line");
            r = gm.TryBeginSitDown("nem_02");
            Check(!r.success, "second Begin while active fails");
            CheckEq(WarRoomFormat.ErrorLine(r.error), "A sit-down is already active with 'nem_02'.", "active sit-down refusal formatted");
            r = gm.TrySitDownMove("bogus");
            Check(!r.success, "unknown move fails");
            CheckEq(WarRoomFormat.ErrorLine(r.error), "Unknown move: 'bogus'.", "unknown move formatted");
            r = gm.TrySitDownMove("walk_out");
            Check(r.success, "walk_out move", r.error);
            Check(!gm.SitDown.active, "walk_out ends the sit-down");
            CheckEq(gm.SitDown.lastOutcome, "walk_out", "walk_out lastOutcome");
            CheckEq(SyndicateFormat.SitDownOutcomeLine(gm.SitDown.lastOutcome, "Sylvia Vane"), "The booth goes quiet. Sylvia Vane stands, drops a bill on the table, and leaves.", "walk_out result line");
            r = gm.TrySitDownMove("reveal_leverage");
            Check(!r.success, "move with no sit-down active fails");
            CheckEq(WarRoomFormat.ErrorLine(r.error), "No sit-down active.", "no sit-down refusal formatted");
            r = gm.TryBeginSitDown("nem_99");
            Check(!r.success, "Begin on unknown nemesis fails");

            // tribute: reveal_leverage (75 vs 45) then demand_tribute (90 vs 50 -> player >= 80)
            r = gm.TryBeginSitDown("nem_03");
            Check(r.success, "TryBeginSitDown(nem_03)", r.error);
            r = gm.TrySitDownMove("reveal_leverage");
            Check(r.success, "move reveal_leverage", r.error);
            CheckEq(gm.SitDown.playerLeverage, 75, "reveal_leverage: player 50 -> 75");
            CheckEq(gm.SitDown.nemesisLeverage, 45, "reveal_leverage: nemesis 50 -> 45");
            CheckEq(gm.SitDown.round, 2, "reveal_leverage: round -> 2");
            CheckEq(gm.SitDown.lastOutcome, "reveal_leverage", "lastOutcome reveal_leverage");
            CheckEq(SyndicateFormat.SitDownLogRow(1, gm.SitDown.lastOutcome, gm.SitDown.playerLeverage, gm.SitDown.nemesisLeverage), "R1 you — Reveal leverage · leverage 75 vs 45", "log row from real leverage");
            gm.AddDirtyCash(-gm.State.player.dirtyCash);
            r = gm.TrySitDownMove("demand_tribute");
            Check(r.success, "move demand_tribute", r.error);
            Check(!gm.SitDown.active, "tribute ends the sit-down");
            CheckEq(gm.SitDown.lastOutcome, "tribute", "tribute lastOutcome");
            CheckEq(gm.State.player.dirtyCash, 250, "tribute pays $250 dirty");
            NemesisState bigEarl = gm.FindNemesis("nem_03");
            CheckEq(bigEarl.grudge, 0, "tribute: grudge 10 -> 0 (relief 10)");
            CheckEq(bigEarl.standing, -15, "tribute: standing -15");
            CheckEq(bigEarl.truceUntilTick, gm.State.tickIndex + 72, "tribute: truce until tick + 72");
            Check(NemesisRules.InTruce(bigEarl, gm.State.tickIndex), "tribute: InTruce now");
            Check(!NemesisRules.InTruce(bigEarl, gm.State.tickIndex + 72), "tribute: truce over at tick + 72");
            CheckEq(SyndicateFormat.NemesisWord(bigEarl.defeated, NemesisRules.InTruce(bigEarl, gm.State.tickIndex), bigEarl.grudge, bigEarl.coupProgress), "Truce", "nemesis state word Truce");
            CheckEq(gm.SitDown.round, 2, "tribute: round stays at the finishing round");
            CheckEq(SyndicateFormat.SitDownOutcomeLine("tribute", bigEarl.displayName), "Big Earl slides the napkin back — terms accepted.", "tribute result line");
            CheckEq(SyndicateFormat.SitDownOutcomeDetail("tribute", cfg.sitDownTributeDirty, cfg.sitDownTruceTicks, cfg.sitDownBreakdownGrudge), "Tribute $250 dirty · truce 72 ticks · grudge down.", "tribute detail line");
            r = gm.TryBeginSitDown("nem_03");
            Check(!r.success, "Begin during the truce fails");
            Check(WarRoomFormat.ErrorLine(r.error).StartsWith("Truce active until tick ", StringComparison.Ordinal), "truce refusal formatted", r.error);

            // truce: round 5 ahead -> truce on the finishing move
            r = gm.TryBeginSitDown("nem_04");
            Check(r.success, "TryBeginSitDown(nem_04)", r.error);
            gm.SitDown.round = 5;
            gm.SitDown.playerLeverage = 60;
            gm.SitDown.nemesisLeverage = 40;
            r = gm.TrySitDownMove("concede_territory");
            Check(r.success, "move concede_territory at round 5", r.error);
            Check(!gm.SitDown.active, "round-5 truce ends the sit-down");
            CheckEq(gm.SitDown.lastOutcome, "truce", "round-5 lastOutcome truce");
            NemesisState ghost = gm.FindNemesis("nem_04");
            CheckEq(ghost.truceUntilTick, gm.State.tickIndex + 72, "truce: truce until tick + 72");
            CheckEq(ghost.grudge, 0, "truce: grudge 10 -> 0");
            CheckEq(ghost.standing, 30, "truce: standing +15 (concede) +15 (finish truce) = 30");
            CheckEq(SyndicateFormat.SitDownOutcomeLine("truce", ghost.displayName), "The Ghost nods once across the table — truce signed.", "truce result line");

            // breakdown: nemesis leverage reaches 80 -> breakdown, grudge +15, ev_09 filed
            r = gm.TryBeginSitDown("nem_05");
            Check(r.success, "TryBeginSitDown(nem_05)", r.error);
            gm.SitDown.playerLeverage = 55;
            gm.SitDown.nemesisLeverage = 75;
            r = gm.TrySitDownMove("demand_tribute");
            Check(r.success, "move demand_tribute with nemesis at 75", r.error);
            Check(!gm.SitDown.active, "breakdown ends the sit-down");
            CheckEq(gm.SitDown.lastOutcome, "breakdown", "breakdown lastOutcome");
            NemesisState kroll = gm.FindNemesis("nem_05");
            CheckEq(kroll.grudge, 25, "breakdown: grudge 10 -> 25");
            CheckEq(kroll.standing, -15, "breakdown: standing -15");
            Check(CaseFileRules.HasEvidence(gm.State, "ev_09"), "breakdown files evidence ev_09");
            CheckEq(gm.CaseWeight, 1, "breakdown: case weight 1 (ev_09 weight 1)");
            CheckEq(SyndicateFormat.SitDownOutcomeLine("breakdown", kroll.displayName), "Nobody moves for a long ten seconds. You leave the coffee getting cold.", "breakdown result line");
            CheckEq(SyndicateFormat.SitDownRoundLine(1, false, kroll.displayName), "Their move — Warden Kroll", "their-move round line");
            CheckEq(SyndicateFormat.SitDownDeadlockLine, "Deadlock — neither of you blinks", "deadlock line");
            CheckEq(SyndicateFormat.SitDownOutcomeDetail("breakdown", cfg.sitDownTributeDirty, cfg.sitDownTruceTicks, cfg.sitDownBreakdownGrudge), "Grudge +15 · evidence ev_09 filed on the case file.", "breakdown detail line");

            // ---- 4) shells: form, costs, capacity, refusals, rollover launder
            gm = NewSyndicateGame(out cfg, out catalog);
            CheckEq(ShellRules.TotalDailyCapacity(gm.State, cfg), 0, "no shells: 0 capacity");
            // Fox-fixture note (Wave F): shell costs / capacities are Core tunables (BalanceConfig
            // lists); derive the expected cash from cfg so a Core rebalance does not stale this flow.
            int cost0 = cfg.shellSetupCosts[0];
            int cost1 = cfg.shellSetupCosts[1];
            int cost2 = cfg.shellSetupCosts[2];
            int startClean = gm.State.player.cleanCash;
            gm.AddCleanCash(cost0 + cost1 + 1000);
            int afterTopUp = startClean + cost0 + cost1 + 1000;
            r = gm.TryFormShell("ashford", "corner_store");
            Check(r.success, "TryFormShell(ashford, corner_store)", r.error);
            CheckEq(gm.State.player.cleanCash, afterTopUp - cost0, "corner_store costs cfg.shellSetupCosts[0] clean");
            CheckEq(gm.Shells.Count, 1, "1 shell formed");
            CheckEq(gm.Shells[0].tierId, "corner_store", "shell tier corner_store");
            CheckEq(gm.Shells[0].cityId, "ashford", "shell city ashford");
            CheckEq(ShellRules.TotalDailyCapacity(gm.State, cfg), cfg.shellDailyCapacities[0], "1 shell: daily capacity from cfg");
            int formed = 0;
            for (int t = 0; t < SyndicateFormat.ShellTierCount; t++) if (ShellRules.TierIndex(gm.Shells[0].tierId) == t) formed++;
            CheckEq(SyndicateFormat.ShellHeader(formed, 4, ShellRules.TotalDailyCapacity(gm.State, cfg)), "Shell companies · 1 of 4 formed · $200 / day capacity", "shells header after 1");
            CheckEq(SyndicateFormat.ShellRowLine(true, "corner_store", 200, 10, 500), "Corner Store · Open · $200 / day · Low audit risk · $500 clean", "corner store row line");
            r = gm.TryFormShell("ashford", "holding_co");
            Check(r.success, "TryFormShell(ashford, holding_co)", r.error);
            CheckEq(gm.State.player.cleanCash, afterTopUp - cost0 - cost1, "holding_co costs cfg.shellSetupCosts[1] clean");
            int twoShellCap = cfg.shellDailyCapacities[0] + cfg.shellDailyCapacities[1];
            CheckEq(ShellRules.TotalDailyCapacity(gm.State, cfg), twoShellCap, "2 shells: summed daily capacity from cfg");
            CheckEq(SyndicateFormat.ShellHeader(2, 4, twoShellCap), "Shell companies · 2 of 4 formed · $800 / day capacity", "shells header after 2");
            CheckEq(SyndicateFormat.ShellRowLine(true, "holding_co", 600, 20, 1500), "Holding Co. · Open · $600 / day · Medium audit risk · $1,500 clean", "holding co row line");
            r = gm.TryFormShell("ashford", "bogus");
            Check(!r.success, "unknown shell tier fails");
            r = gm.TryFormShell("nowhere", "trust");
            Check(!r.success, "unknown city fails");
            r = gm.TryFormShell("ashford", "trust");
            Check(!r.success, "trust with too little clean fails");
            CheckEq(WarRoomFormat.ErrorLine(r.error), "Not enough clean cash — need $" + cost2 + ", have $" + (afterTopUp - cost0 - cost1) + ".", "shell refusal formatted");
            // rollover: launder up to $800/day from dirty (cap 500 here) and run audits
            gm.AddDirtyCash(500);
            CheckEq(gm.State.player.dirtyCash, 500, "dirty cash at the $500 cap (no laundering front owned)");
            long toRoll = 24L - (gm.State.tickIndex % 24L);
            gm.AdvanceTicks((int)toRoll);
            CheckEq(gm.State.player.dirtyCash, 0, "rollover: dirty cash laundered through the shells");
            Check(gm.State.player.totalLaundered >= 450, "rollover: totalLaundered >= 450 (500 unless an audit seized the 10% first)", "laundered=" + gm.State.player.totalLaundered);
            Check(gm.Shells.Count == 2 && gm.Shells[0].audited >= 0, "rollover: audits processed without touching the shell list");

            // ---- 5) case file: weights, header %, dismiss cost & refusals
            gm = NewSyndicateGame(out cfg, out catalog);
            long tick0 = gm.State.tickIndex;
            Check(CaseFileRules.AddEvidence(gm.State, cfg, "ev_01", tick0), "AddEvidence(ev_01)");
            CheckEq(gm.CaseWeight, 3, "ev_01 weight 3");
            CheckEq(gm.CaseFile[0].tickAcquired, tick0, "ev_01 filed at the current tick");
            CheckEq(SyndicateFormat.CaseHeader(gm.CaseWeight, 20), "RICO case file · 15%", "case header from real weight");
            CheckEq(SyndicateFormat.CaseRowLine("ev_01", 3, CaseFileRules.HasEvidence(gm.State, "ev_01")), "Wiretap Transcripts · Weight 3 · Known", "case row line (Core order)");
            CheckEq(SyndicateFormat.CaseObtainedLine("ev_01", true, gm.CaseFile[0].tickAcquired), "Wiretap planted and not swept · filed tick " + tick0, "case obtained line from real tick");
            Check(!CaseFileRules.AddEvidence(gm.State, cfg, "ev_01", tick0), "AddEvidence de-dupes ev_01");
            Check(CaseFileRules.AddEvidence(gm.State, cfg, "ev_04", tick0), "AddEvidence(ev_04)");
            CheckEq(gm.CaseWeight, 6, "ev_01 + ev_04 = weight 6 (3 + 3)");
            CheckEq(CaseFileRules.WeightOf("ev_02", cfg), 2, "ev_02 weight 2 (undercover buyer)");
            CheckEq(CaseFileRules.WeightOf("ev_10", cfg), 1, "ev_10 weight 1 (booking sheet)");
            CheckEq(CaseFileRules.LabelOf("ev_02"), "undercover buyer", "Core label ev_02");
            CheckEq(SyndicateFormat.CaseRowLine("ev_02", CaseFileRules.WeightOf("ev_02", cfg), false), "Undercover Buys · Weight 2 · Not on file", "ev_02 row uses Core's undercover buyer slot");
            CheckEq(SyndicateFormat.CasePercent(gm.CaseWeight, 20), 30, "6 / 20 = 30%");
            CheckEq(SyndicateFormat.CaseNote(gm.CaseWeight, cfg.caseWeightFallThreshold, 20), "Task-force raids at 18 / 20", "case note below the fall weight");
            CheckEq(SyndicateFormat.CaseLawLine(LawTierRules.LabelFor(LawTierRules.TierFor(gm.State, "ashford", cfg, catalog))), "Law tier: Beat cops", "law tier line below the RICO weight");
            CheckEq(CaseFileRules.DismissCost(gm.State, cfg, catalog), 150, "dismiss cost $150 clean");
            gm.AddCleanCash(200); // clean 250
            r = gm.TryDismissEvidence("ev_01");
            Check(r.success, "TryDismissEvidence(ev_01)", r.error);
            CheckEq(gm.State.player.cleanCash, 100, "dismiss costs $150 clean");
            CheckEq(gm.CaseWeight, 3, "ev_04 remains: weight 3");
            Check(!CaseFileRules.HasEvidence(gm.State, "ev_01"), "ev_01 removed from the case file");
            r = gm.TryDismissEvidence("ev_01");
            Check(!r.success, "dismissing a node that is not on file fails");
            CheckEq(WarRoomFormat.ErrorLine(r.error), "No such evidence: 'ev_01'.", "missing evidence refusal formatted");

            // ---- 6) storylets: pending only, choice branches (0 = take, 1 = alt), refusals
            gm = NewSyndicateGame(out cfg, out catalog);
            CheckEq(SyndicateFormat.SideHeader(gm.PendingStoryletId.Length > 0 ? 1 : 0, gm.Catalog.storylets.Count), "Stories · 0 active · 12 templates", "stories header with nothing pending");
            gm.State.player.pendingStoryletId = "side_05";
            CheckEq(gm.PendingStoryletId, "side_05", "PendingStoryletId side_05");
            CheckEq(SyndicateFormat.SideHeader(1, 12), "Stories · 1 active · 12 templates", "stories header with 1 active");
            Check(SyndicateFormat.SideActiveCard(gm.PendingStoryletId).StartsWith("Active · The Mayor's IOU", StringComparison.Ordinal), "pending card uses the slot title", SyndicateFormat.SideActiveCard(gm.PendingStoryletId));
            r = gm.TryResolveStorylet("side_02", 0);
            Check(!r.success, "resolving a storylet that is not pending fails");
            CheckEq(WarRoomFormat.ErrorLine(r.error), "Storylet not pending: 'side_02'.", "not-pending refusal formatted");
            r = gm.TryResolveStorylet("side_05", 5);
            Check(!r.success, "choice 5 fails");
            CheckEq(WarRoomFormat.ErrorLine(r.error), "Choice must be 0 or 1.", "bad choice formatted");
            gm.AddDirtyCash(-gm.State.player.dirtyCash);
            int respectBeforeSide = gm.State.player.respect;
            r = gm.TryResolveStorylet("side_05", 0);
            Check(r.success, "TryResolveStorylet(side_05, 0)", r.error);
            CheckEq(gm.PendingStoryletId, "", "resolve clears the pending storylet");
            CheckEq(gm.State.player.dirtyCash, 200, "side_05 choice 0: dirty +200");
            Check(CaseFileRules.HasEvidence(gm.State, "ev_09"), "side_05 choice 0 files ev_09");
            CheckEq(gm.State.player.respect, respectBeforeSide, "side_05 choice 0 leaves Respect unchanged");
            r = gm.TryResolveStorylet("side_05", 0);
            Check(!r.success, "second resolve fails");
            CheckEq(WarRoomFormat.ErrorLine(r.error), "No storylet pending.", "no-pending refusal formatted");
            gm.State.player.pendingStoryletId = "side_01";
            int dirtyBeforeAlt = gm.State.player.dirtyCash;
            r = gm.TryResolveStorylet("side_01", 1);
            Check(r.success, "TryResolveStorylet(side_01, 1) alt branch", r.error);
            CheckEq(gm.State.player.respect, respectBeforeSide + 2, "side_01 alt: Respect +2");
            CheckEq(gm.State.player.dirtyCash, dirtyBeforeAlt, "side_01 alt: dirty untouched");
            PlayerProgress player = gm.State.player;
            Check(StoryletRules.HistoryOf(player, "side_05") == null, "resolving does not write storylet history (only the director does)");

            // ---- 7) endings: walk away (ghost) gate, reward, refusals
            gm = NewSyndicateGame(out cfg, out catalog);
            r = gm.TryWalkAway();
            Check(!r.success, "walk away with $0 dirty fails");
            CheckEq(WarRoomFormat.ErrorLine(r.error), "Not enough dirty cash — need $5000, have $0.", "walk-away refusal formatted");
            gm.AddDirtyCash(300);
            r = gm.TryBuyBusiness("ashford_spur");
            Check(r.success, "buy the Rusty Spur (laundering front lifts the dirty cap)", r.error);
            gm.AddDirtyCash(5000);
            CheckEq(gm.State.player.dirtyCash, 5000, "dirty 5000 with a laundering front owned");
            string endedOutcome = "";
            string endedReason = "";
            Action<string, string> capture = (o, why) => { endedOutcome = o; endedReason = why; };
            GameEvents.OnRunEnded += capture;
            r = gm.TryWalkAway();
            GameEvents.OnRunEnded -= capture;
            Check(r.success, "TryWalkAway with $5000 dirty", r.error);
            CheckEq(gm.RunOutcome, RunOutcomes.EndingGhost, "TryWalkAway sets ending_ghost");
            Check(RunOutcomes.IsEnding(gm.RunOutcome), "RunOutcomes.IsEnding(ending_ghost)");
            Check(RunOutcomes.IsOver(gm.RunOutcome), "RunOutcomes.IsOver(ending_ghost)");
            CheckEq(endedOutcome, RunOutcomes.EndingGhost, "OnRunEnded raised with ending_ghost");
            CheckEq(endedReason, EndingRules.ReasonGhost, "OnRunEnded reason is EndingRules.ReasonGhost");
            CheckEq(SyndicateFormat.EndingKicker(gm.RunOutcome), "ENDING · GHOST", "ending kicker from the live outcome");
            CheckEq(SyndicateFormat.EndingTitle(gm.RunOutcome), "The Ghost", "ending title from the live outcome");
            Check(SyndicateFormat.EndingEpilogue(gm.RunOutcome).IndexOf("passport", StringComparison.Ordinal) >= 0, "ghost epilogue copy");
            int day = GameClock.DayOf(gm.State.tickIndex, cfg);
            Check(SyndicateFormat.EndingStatsLine(day, 0, (int)gm.State.player.totalDirtyEarned, gm.CaseWeight, 20).StartsWith("Day 1 · 0 cities · $", StringComparison.Ordinal), "ending stats line from the live state");
            string endedOutcome2 = "";
            Action<string, string> capture2 = (o, why) => { endedOutcome2 = o; };
            GameEvents.OnRunEnded += capture2;
            r = gm.TryWalkAway();
            GameEvents.OnRunEnded -= capture2;
            Check(!r.success, "second TryWalkAway fails");
            CheckEq(WarRoomFormat.ErrorLine(r.error), "Run is already over.", "already-over refusal formatted");
            CheckEq(endedOutcome2, "", "no OnRunEnded raised on the refusal");

            // ---- 8) finale quests -> kingpin ending (2 shells + finaleComplete from claiming q_finale_4)
            gm = NewSyndicateGame(out cfg, out catalog);
            // Wave F: shell costs are Core tunables (cfg.shellSetupCosts) — top up from cfg so a rebalance does not stale this setup.
            gm.AddCleanCash(cfg.shellSetupCosts[0] + cfg.shellSetupCosts[1] + 1000);
            Check(gm.TryFormShell("ashford", "corner_store").success, "finale setup: corner_store shell");
            Check(gm.TryFormShell("ashford", "holding_co").success, "finale setup: holding_co shell");
            CheckEq(ShellRules.Count(gm.State), cfg.endingKingpinShells, "finale setup: 2 shells = endingKingpinShells");
            r = gm.TryBuyBusiness("new_york_hq");
            Check(r.success, "finale setup: buy the last ladder city's HQ (new_york_hq)", r.error);
            Check(QuestRules.OwnsLastLadderHq(gm.State, catalog), "finale setup: OwnsLastLadderHq true");
            gm.State.player.capturedCityIds.AddRange(new[] { "ashford", "city_b", "millport", "st_jude", "timberline", "new_york" });
            gm.AdvanceTicks(1);
            CheckEq(QuestRules.Find(gm.State.player.quests, "q_finale_1").state, QuestStates.Completed, "q_finale_1 completed (4+ cities controlled)");
            CheckEq(QuestRules.Find(gm.State.player.quests, "q_finale_2").state, QuestStates.Locked, "q_finale_2 locked until q_finale_1 is claimed");
            CheckEq(WarRoomFormat.QuestFactionHeader("Finale", 1, 4), "Finale — 1 of 4 done", "finale header copy");
            string finaleEnded = "";
            Action<string, string> captureFinale = (o, why) => { finaleEnded = o; };
            GameEvents.OnRunEnded += captureFinale;
            r = gm.TryClaimQuest("q_finale_1");
            Check(r.success, "TryClaimQuest(q_finale_1)", r.error);
            CheckEq(QuestRules.Find(gm.State.player.quests, "q_finale_1").state, QuestStates.Claimed, "q_finale_1 claimed");
            CheckEq(QuestRules.Find(gm.State.player.quests, "q_finale_2").state, QuestStates.Completed, "q_finale_1 claim unlocks q_finale_2 (6 cities -> completed)");
            Check(!gm.FinaleComplete, "finaleComplete still false after q_finale_1");
            CheckEq(finaleEnded, "", "no ending yet after q_finale_1");
            r = gm.TryClaimQuest("q_finale_2");
            Check(r.success, "TryClaimQuest(q_finale_2)", r.error);
            CheckEq(QuestRules.Find(gm.State.player.quests, "q_finale_2").state, QuestStates.Claimed, "q_finale_2 claimed");
            CheckEq(QuestRules.Find(gm.State.player.quests, "q_finale_3").state, QuestStates.Completed, "q_finale_2 claim unlocks q_finale_3 (case weight 0 < 18 -> completed)");
            r = gm.TryClaimQuest("q_finale_3");
            Check(r.success, "TryClaimQuest(q_finale_3) with case weight 0 < 18", r.error);
            CheckEq(QuestRules.Find(gm.State.player.quests, "q_finale_3").state, QuestStates.Claimed, "q_finale_3 claimed");
            CheckEq(QuestRules.Find(gm.State.player.quests, "q_finale_4").state, QuestStates.Completed, "q_finale_3 claim unlocks q_finale_4 (own last HQ -> completed)");
            Check(!gm.FinaleComplete, "finaleComplete still false before q_finale_4");
            r = gm.TryClaimQuest("q_finale_4");
            GameEvents.OnRunEnded -= captureFinale;
            Check(r.success, "TryClaimQuest(q_finale_4)", r.error);
            Check(gm.FinaleComplete, "claiming q_finale_4 sets FinaleComplete");
            CheckEq(gm.RunOutcome, RunOutcomes.EndingKingpin, "finale + 2 shells -> ending_kingpin");
            CheckEq(finaleEnded, RunOutcomes.EndingKingpin, "OnRunEnded raised with ending_kingpin");
            Check(RunOutcomes.IsEnding(gm.RunOutcome) && RunOutcomes.IsOver(gm.RunOutcome), "ending_kingpin terminal");
            CheckEq(gm.RunOutcomeReason, EndingRules.ReasonKingpin, "ending_kingpin reason");
            CheckEq(SyndicateFormat.EndingKicker(gm.RunOutcome), "ENDING · CLEAN GETAWAY", "kingpin kicker");
            CheckEq(SyndicateFormat.EndingTitle(gm.RunOutcome), "The Legitimate Tycoon", "kingpin title");
            bool reachedLogged = false;
            for (int i = 0; i < gm.State.log.Count; i++)
            {
                if (gm.State.log[i] != null && gm.State.log[i].type == WorldEventTypes.EndingReached) reachedLogged = true;
            }
            Check(reachedLogged, "ending_reached logged on the claim");
            // a second claim after the run ended cannot start a new ending
            r = gm.TryClaimQuest("q_finale_4");
            Check(!r.success, "claiming q_finale_4 twice fails");
            CheckEq(WarRoomFormat.ErrorLine(r.error), "Already claimed: 'q_finale_4'.", "already-claimed finale refusal");
            CheckEq(gm.RunOutcome, RunOutcomes.EndingKingpin, "ending stays ending_kingpin");

            // ---- 9) endings strip / gates computed from live state
            CheckEq(SyndicateFormat.EndingsLine(false, true, false, false, ""), "Endings: Iron Don locked · Legitimate Tycoon available · King of Ashes locked · The Ghost locked", "endings strip mid-run");
            CheckEq(SyndicateFormat.EndingsLine(false, false, false, false, ""), "Endings: Iron Don locked · Legitimate Tycoon locked · King of Ashes locked · The Ghost locked", "strip with no reached id");
            CheckEq(SyndicateFormat.EndingsLine(false, false, false, false, gm.RunOutcome), "Endings: Iron Don locked · Legitimate Tycoon ✓ · King of Ashes locked · The Ghost locked", "strip with the live reached ending");
            CheckEq(SyndicateFormat.EndingsLine(false, false, false, false, RunOutcomes.EndingKingpin), "Endings: Iron Don locked · Legitimate Tycoon ✓ · King of Ashes locked · The Ghost locked", "strip marks the reached ending with a check");
            Check(EndingRules.ControlsEveryCity(gm.State) == false, "ControlsEveryCity false with 3 of 4 cities unowned");
        }

        // ================================================================== character select (20 playable characters)

        private static void AddSelectCity(WorldCatalog c, string id, string displayName, int unlockLevel)
        {
            c.cities.Add(new CityData
            {
                id = id, displayName = displayName, sceneName = "", unlockLevel = unlockLevel, startingFactionId = "",
                neighbors = new List<string>(), districts = new List<DistrictData>(), businessSites = new List<string>()
            });
        }

        private static WorldCatalog BuildCharacterSelectCatalog()
        {
            WorldCatalog c = BuildCatalog(); // ashford, city_b, millport + products, factions, sites, businesses
            AddSelectCity(c, "st_jude", "St. Jude Parish", 3);
            AddSelectCity(c, "timberline", "Timberline", 1);
            AddSelectCity(c, "cedar_crest", "Cedar Crest", 3);
            AddSelectCity(c, "caldera", "Caldera City", 5);
            AddSelectCity(c, "new_york", "New York", 6);

            string[] boonIds =
            {
                "still_hand", "chemists_palette", "regulars", "the_clipboard", "confessional", "frat_route", "courtroom_read",
                "cold_deck", "river_markers", "second_deal", "long_odds", "tell", "cage_sense", "bookies_ear",
                "botany_degree", "the_old_rooms", "chemists_kit", "pass_runner", "lab_method", "rare_palate"
            };
            string[] ids = CharacterSelectFormat.AllIds();
            for (int i = 0; i < ids.Length; i++)
            {
                string id = ids[i];
                string family = CharacterSelectFormat.FamilyOf(id);
                MoneyScheme scheme = family == "okane" ? MoneyScheme.Alcohol : (family == "beaumont" ? MoneyScheme.Gambling : MoneyScheme.Bud);
                string homeProduct = family == "halloran" ? "herb" : (family == "okane" ? "packs" : "parts");
                c.playableCharacters.Add(new PlayableCharacterData
                {
                    id = id,
                    displayName = CharacterSelectFormat.DisplayName(id),
                    shortName = CharacterSelectFormat.RoleTag(id),
                    roleTag = CharacterSelectFormat.RoleTag(id),
                    age = CharacterSelectFormat.Age(id),
                    familyId = family,
                    familyDisplay = CharacterSelectFormat.FamilyName(family),
                    mainScheme = scheme,
                    homeProductId = homeProduct,
                    startCityId = CharacterSelectFormat.StartCityId(id),
                    tier = CharacterSelectFormat.Tier(id),
                    standingBand = CharacterSelectFormat.StandingBand(id),
                    standingLine = CharacterSelectFormat.StandingNote(id),
                    skill = CharacterSelectFormat.Skill(id),
                    boonId = boonIds[i],
                    boonName = CharacterSelectFormat.BoonName(id),
                    boonText = CharacterSelectFormat.BoonDesc(id),
                    bondName = CharacterSelectFormat.BondName(id),
                    bondCityId = CharacterSelectFormat.BondCityId(id),
                    bio = CharacterSelectFormat.Bio(id),
                    modelKey = CharacterSelectFormat.ModelKey(id)
                });
            }
            return c;
        }

        private static void CharacterSelectFlow()
        {
            GameEvents.Reset();
            BalanceConfig cfg = QuietConfig();
            WorldCatalog catalog = BuildCharacterSelectCatalog();
            GameManager gm = new GameManager(cfg, catalog);

            // ---- catalog: the 20 playable characters (Core data)
            CheckEq(catalog.playableCharacters.Count, 20, "catalog: 20 playable characters");
            PlayableCharacterData hart = catalog.FindPlayableCharacter("hart_winslow");
            Check(hart != null, "FindPlayableCharacter(hart_winslow)");
            Check(catalog.FindPlayableCharacter("nobody") == null, "FindPlayableCharacter(nobody) null");
            CheckEq(hart.displayName, "Hartley \"Hart\" Winslow", "hart displayName");
            CheckEq(hart.startCityId, "caldera", "hart startCityId caldera");
            CheckEq(hart.tier, 5, "hart tier 5");
            CheckEq(hart.modelKey, "Char_hart_winslow", "hart modelKey Char_hart_winslow");
            int okane = 0, beaumont = 0, halloran = 0;
            for (int i = 0; i < catalog.playableCharacters.Count; i++)
            {
                string fam = catalog.playableCharacters[i].familyId;
                if (fam == "okane") okane++;
                else if (fam == "beaumont") beaumont++;
                else if (fam == "halloran") halloran++;
                CheckEq(catalog.playableCharacters[i].modelKey, "Char_" + catalog.playableCharacters[i].id, "model key Char_<id> for " + catalog.playableCharacters[i].id);
            }
            CheckEq(okane, 7, "catalog: O'Kane 7");
            CheckEq(beaumont, 7, "catalog: Beaumont 7");
            CheckEq(halloran, 6, "catalog: Halloran 6");

            // ---- legacy NewGame() = NewGame("")
            gm.NewGame();
            CheckEq(gm.State.player.characterId, "", "legacy NewGame: characterId empty");
            CheckEq(gm.State.player.homeCityId, "ashford", "legacy NewGame: home ashford");
            CheckEq(gm.State.player.rivalClaimants.Count, 0, "legacy NewGame: no rival claimants");

            // ---- NewGame("hart_winslow"): T5 Caldera start, pre-unlocked, rivals, courtroom_read boon
            gm.NewGame("hart_winslow");
            CheckEq(gm.State.player.characterId, "hart_winslow", "NewGame(hart_winslow): characterId");
            CheckEq(gm.State.player.homeCityId, "caldera", "NewGame(hart_winslow): homeCityId caldera");
            CheckEq(gm.State.player.currentCityId, "caldera", "NewGame(hart_winslow): currentCityId caldera");
            Check(gm.State.player.unlockedCityIds.Contains("caldera"), "NewGame(hart_winslow): caldera in unlockedCityIds");
            Check(CharacterSelectRules.IsCityUnlocked(gm.State.player, catalog.FindCity("caldera")), "caldera usable at level 1 (pre-unlocked)");
            Check(!CharacterSelectRules.IsCityUnlocked(gm.State.player, catalog.FindCity("new_york")), "new_york still locked (unlock 6, level 1)");
            CheckEq(gm.State.player.rivalClaimants.Count, 19, "NewGame(hart_winslow): 19 rival claimants");
            bool hasSelf = false;
            bool macAtAshford = false;
            for (int i = 0; i < gm.State.player.rivalClaimants.Count; i++)
            {
                RivalClaimant rc = gm.State.player.rivalClaimants[i];
                if (rc.characterId == "hart_winslow") hasSelf = true;
                if (rc.characterId == "mac_tulley" && rc.cityId == "ashford") macAtAshford = true;
            }
            Check(!hasSelf, "rival claimants exclude the chosen character");
            Check(macAtAshford, "rival claimant mac_tulley claims ashford");
            CheckEq(gm.State.player.respect, cfg.startRespect + cfg.boonStartRespect, "courtroom_read boon: start Respect +20");

            // ---- NewGame("mac_tulley") default T1 start
            gm.NewGame("mac_tulley");
            CheckEq(gm.State.player.characterId, "mac_tulley", "NewGame(mac_tulley): characterId");
            CheckEq(gm.State.player.currentCityId, "ashford", "NewGame(mac_tulley): currentCityId ashford");
            CheckEq(gm.State.player.homeCityId, "ashford", "NewGame(mac_tulley): homeCityId ashford");
            Check(gm.State.player.unlockedCityIds.Contains("ashford"), "NewGame(mac_tulley): ashford in unlockedCityIds");
            CheckEq(gm.State.player.rivalClaimants.Count, 19, "NewGame(mac_tulley): 19 rival claimants");
            CheckEq(gm.State.player.respect, cfg.startRespect, "mac_tulley: no start Respect boon");

            // ---- all 20: characterId + start city + pre-unlocked start city + 19 rivals
            string[] ids = CharacterSelectFormat.AllIds();
            for (int i = 0; i < ids.Length; i++)
            {
                string id = ids[i];
                PlayableCharacterData def = catalog.FindPlayableCharacter(id);
                gm.NewGame(id);
                CheckEq(gm.State.player.characterId, id, "NewGame(" + id + "): characterId");
                CheckEq(gm.State.player.currentCityId, def.startCityId, "NewGame(" + id + "): start city " + def.startCityId);
                Check(gm.State.player.unlockedCityIds.Contains(def.startCityId), "NewGame(" + id + "): start city pre-unlocked");
                Check(CharacterSelectRules.IsCityUnlocked(gm.State.player, catalog.FindCity(def.startCityId)), "NewGame(" + id + "): IsCityUnlocked(start)");
                CheckEq(gm.State.player.rivalClaimants.Count, 19, "NewGame(" + id + "): 19 rival claimants");
            }

            // ---- unknown id: ArgumentException, previous run kept
            gm.NewGame("mac_tulley");
            bool threw = false;
            try { gm.NewGame("nobody"); }
            catch (ArgumentException) { threw = true; }
            Check(threw, "NewGame(unknown id) throws ArgumentException");
            CheckEq(gm.State.player.characterId, "mac_tulley", "unknown id keeps the previous run");

            // ---- format overlay driven by Core's PlayableCharacterData
            for (int i = 0; i < catalog.playableCharacters.Count; i++)
            {
                PlayableCharacterData def = catalog.playableCharacters[i];
                CityData city = catalog.FindCity(def.startCityId);
                string cityName = city != null ? city.displayName : def.startCityId;
                CharacterSelectFormat.CharacterCard card = CharacterSelectFormat.Resolve(def.id, def.displayName, def.roleTag, def.age,
                    def.familyDisplay, "Spirits (Alcohol)", cityName, def.tier, def.standingBand, def.standingLine, def.skill,
                    def.boonName, def.boonText, def.bondName, "", false, "", def.bio);
                Check(card.valid, "card valid for " + def.id);
                CheckEq(CharacterSelectFormat.TitleLine(card, false), def.displayName + " · " + def.roleTag, "title line for " + def.id);
                Check(CharacterSelectFormat.StartLine(card).StartsWith("Start: " + cityName + " · T" + def.tier, StringComparison.Ordinal), "start line for " + def.id, CharacterSelectFormat.StartLine(card));
                Check(CharacterSelectFormat.MetaLine(card).StartsWith(def.age + " · " + def.familyDisplay, StringComparison.Ordinal), "meta line for " + def.id, CharacterSelectFormat.MetaLine(card));
                Check(CharacterSelectFormat.DetailText(card).Split('\n').Length == 8, "detail block is 8 lines for " + def.id);
                Check(CharacterSelectFormat.CardRowText(card, false).StartsWith(def.displayName + " · " + def.roleTag, StringComparison.Ordinal), "row text starts with name for " + def.id);
                CheckEq(CharacterSelectFormat.ConfirmLabel(card), "Start as " + def.displayName, "confirm label for " + def.id);
                CheckEq(CharacterSelectFormat.ModelKey(def.id), def.modelKey, "format model key == Core modelKey for " + def.id);
            }
            // Core fields win over the table; missing/empty fields fall back to the table
            CharacterSelectFormat.CharacterCard over = CharacterSelectFormat.Resolve("mac_tulley", "Core Name", "", 0, "", "", "", 0,
                "Lower", "core standing line", "", "", "Core boon text", "", "", false, "", "Core bio");
            CheckEq(over.name, "Core Name", "Resolve: Core display name wins");
            CheckEq(over.roleTag, "The Still Hand", "Resolve: role falls back to the table");
            CheckEq(over.age, 47, "Resolve: age falls back to the table");
            CheckEq(over.standingBand, "Lower", "Resolve: Core standing band wins");
            CheckEq(over.standingId, "lower", "Resolve: standingId derived from the band word");
            CheckEq(over.boonDesc, "Core boon text", "Resolve: Core boon text wins");
            CheckEq(over.bio, "Core bio", "Resolve: Core bio wins");
            CheckEq(over.familyName, "O'Kane", "Resolve: family falls back to the table");
            CharacterSelectFormat.CharacterCard unknown = CharacterSelectFormat.Resolve("core_only", "Core Only", "The Cipher", 30, "Beaumont", "Gambling", "Red Mesa", 2,
                "Middle", "line", "skill", "Boon", "desc", "Bond", "Red Mesa", false, "note", "bio");
            Check(unknown.valid, "Resolve: an id outside the table still builds a valid card from Core data");
            CheckEq(unknown.name, "Core Only", "Resolve: core-only name");
            Check(CharacterSelectFormat.CardLines(unknown, true)[0].StartsWith("> Core Only · The Cipher", StringComparison.Ordinal), "core-only title line");
        }

        // ------------------------------------------------------------------ title screen copy

        private static void TitleCopy()
        {
            CheckEq(Underlord.UI.TitleFormat.Title, "UNDERLORD", "title wordmark");
            CheckEq(Underlord.UI.TitleFormat.Kicker, "A HEARTLAND CRIME STORY", "title kicker");
            CheckEq(Underlord.UI.TitleFormat.Subtitle, "THE RETURN", "title subtitle");
            CheckEq(Underlord.UI.TitleFormat.Tagline, "Twenty years gone. The corridor is still for sale.", "title hook");
            CheckEq(Underlord.UI.TitleFormat.TaglineLines, "THE RETURN\nTwenty years gone. The corridor is still for sale.", "title tagline display lines");
            CheckEq(Underlord.UI.TitleFormat.RowCount, 5, "title menu row count (5)");
            CheckEq(Underlord.UI.TitleFormat.RowLabel(0), "CONTINUE", "title row 0 Continue");
            CheckEq(Underlord.UI.TitleFormat.RowLabel(1), "NEW GAME", "title row 1 New Game");
            CheckEq(Underlord.UI.TitleFormat.RowLabel(2), "LOAD", "title row 2 Load");
            CheckEq(Underlord.UI.TitleFormat.RowLabel(3), "SETTINGS", "title row 3 Settings");
            CheckEq(Underlord.UI.TitleFormat.RowLabel(4), "QUIT", "title row 4 Quit");
            CheckEq(Underlord.UI.TitleFormat.NewGame, "NEW GAME", "title new-game label");
            CheckEq(Underlord.UI.TitleFormat.EnterAshford, "NEW GAME", "legacy EnterAshford label = NEW GAME");
            CheckEq(Underlord.UI.TitleFormat.Continue, "CONTINUE", "title continue label");
            CheckEq(Underlord.UI.TitleFormat.Quit, "QUIT", "title quit label");
            CheckEq(Underlord.UI.TitleFormat.Hint, "[W/S] select · [Enter] confirm · [C] credits · [Esc] quit", "title hint");
            CheckEq(Underlord.UI.TitleFormat.HintButtonsOnly, Underlord.UI.TitleFormat.Hint, "legacy HintButtonsOnly = Hint");
            CheckEq(Underlord.UI.TitleFormat.Credit, "UNDERLORD · v3.3 · a Heartland story", "title credit");
            CheckEq(Underlord.UI.TitleFormat.HasSaveLabel(false), "NEW GAME", "HasSaveLabel(false)");
            CheckEq(Underlord.UI.TitleFormat.HasSaveLabel(true), "CONTINUE", "HasSaveLabel(true)");
            CheckEq(Underlord.UI.TitleFormat.HintFor(true), "[W/S] select · [Enter] confirm · [C] credits · [Esc] quit", "HintFor(true)");
            CheckEq(Underlord.UI.TitleFormat.HintFor(false), "[W/S] select · [Enter] confirm · [C] credits · [Esc] quit", "HintFor(false)");
            CheckEq(Underlord.UI.TitleFormat.NoSavesLine, "No saves yet.", "title No saves line");
            CheckEq(Underlord.UI.TitleFormat.SettingsUnavailableLine, "Settings unavailable.", "title Settings unavailable line");
            CheckEq(Underlord.UI.TitleFormat.RowId(2), "title_load", "title Load row id");
            CheckEq(Underlord.UI.TitleFormat.RowId(3), "title_settings", "title Settings row id");
        }

    }
}
