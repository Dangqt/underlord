using System;
using System.Collections.Generic;
using System.Globalization;
using Underlord.Core;

namespace BalanceSim
{
    /// <summary>
    /// Engine-free economy balance simulator: plays the Heartland Corridor ladder by script
    /// through the public GameManager API on the REAL seeded catalog (CoreDataSeeder via an
    /// in-memory AssetDatabase stub, same approach as the seedcheck harness).
    ///
    /// Usage: dotnet run --project Tools/BalanceSim -- --days 60 [--sales 12] [--quality 1.0]
    ///        [--no-mix] [--table 5] [--voiced] [--strict]
    /// Prints: every N days a table row (day, tick, clean, dirty, sites, cities, level/xp,
    /// respect, max heat, cumulative laundered, blocker), the milestone timeline, the metrics
    /// summary, and PASS/FAIL checks. Exit code 0 unless --strict and a check failed.
    /// </summary>
    public static class Program
    {
        private static int _pass;
        private static int _fail;

        public static int Main(string[] args)
        {
            Options opt = ParseArgs(args);
            BalanceConfig cfg;
            WorldCatalog cat = SeededWorld.Build(out cfg);
            GameManager gm = new GameManager(cfg, cat);
            gm.NewGame();

            Milestones ms = new Milestones();
            Bot bot = new Bot(gm, cfg, cat, opt, ms);
            List<DayRow> table = new List<DayRow>();
            table.Add(bot.Sample()); // day 1, tick 7 (start)

            int minClean = int.MaxValue, minDirty = int.MaxValue;
            long endTick = (long)opt.Days * 24L; // end of Day N (rollover into Day N+1)
            long guard = 0;
            while (gm.State.tickIndex < endTick && guard++ < 2000000)
            {
                bot.Act();
                if (gm.State.tickIndex >= endTick) break;
                if (!gm.AdvanceTick())
                {
                    // Wave A schedule: the live clock locks 04:00-06:59 (AdvanceTick refuses);
                    // sleeping carries the day to wakeHour 07:00 just as the player would.
                    gm.Sleep();
                    if (gm.State.tickIndex > endTick) break;
                }
                PlayerProgress p = gm.State.player;
                if (p.cleanCash < minClean) minClean = p.cleanCash;
                if (p.dirtyCash < minDirty) minDirty = p.dirtyCash;
                if (gm.State.tickIndex % 24L == 0L)
                {
                    int day = GameClock.DayOf(gm.State.tickIndex, cfg);
                    if (day % opt.TableEvery == 0) table.Add(bot.Sample());
                }
            }
            DayRow last = bot.Sample();
            if (table.Count == 0 || table[table.Count - 1].Tick != last.Tick) table.Add(last);

            Console.WriteLine("=== UNDERLORD balance sim ===");
            Console.WriteLine("seeded catalog: cities=" + cat.cities.Count + " sites=" + cat.sites.Count + " products=" + cat.products.Count
                + " ingredients=" + cat.ingredients.Count + " effects=" + cat.effects.Count + " businesses=" + cat.businesses.Count
                + " underlinks=" + cat.underlinks.Count + " mutations=" + cat.mutationRules.Count + " storylets=" + cat.storylets.Count + " nemeses=" + cat.nemeses.Count);
            Console.WriteLine("options: days=" + opt.Days + " salesPerDay=" + opt.SalesPerDay + " mixQuality=" + opt.MixQuality.ToString("0.0#", CultureInfo.InvariantCulture)
                + " mixIngredients=" + opt.MixIngredients + " tableEvery=" + opt.TableEvery);
            Console.WriteLine();

            // ---------------------------------------------------------------- table
            Console.WriteLine("day  tick    clean     dirty     bank  sites cities lvl/xp      respect maxHeat launderΔ  blocker");
            for (int i = 0; i < table.Count; i++)
            {
                DayRow r = table[i];
                int delta = i == 0 ? r.LaunderedCumulative : r.LaunderedCumulative - table[i - 1].LaunderedCumulative;
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    "{0,3}  {1,5}  {2,7}  {3,7}  {4,7} {5,5} {6,6} {7,2}/{8,-5} {9,7} {10,7} {11,8}  {12}",
                    r.Day, r.Tick, r.Clean, r.Dirty, r.Bank, r.Sites, r.Cities, r.Level, r.Xp, r.Respect, r.MaxHeat, delta, Shorten(r.Blocker, 70)));
            }
            Console.WriteLine();

            // ---------------------------------------------------------------- metrics
            Console.WriteLine("=== metrics ===");
            Console.WriteLine("first site:         " + DayOf(ms.FirstSiteTick, cfg));
            Console.WriteLine("first lieutenant:   " + DayOf(ms.FirstLieutenantTick, cfg));
            Console.WriteLine("first shell:        " + DayOf(ms.FirstShellTick, cfg));
            Console.WriteLine("first sit-down:     " + DayOf(ms.FirstSitDownTick, cfg));
            Console.WriteLine("first convoy:       " + DayOf(ms.FirstConvoyTick, cfg));
            Console.WriteLine("first ending:       " + (ms.FirstEndingTick >= 0 ? DayOf(ms.FirstEndingTick, cfg) + " -> " + ms.EndingId : "none"));
            Console.WriteLine("run outcome:        " + gm.State.player.runOutcome + (string.IsNullOrEmpty(gm.State.player.runOutcomeReason) ? "" : " (" + gm.State.player.runOutcomeReason + ")")
                + (ms.WonTick >= 0 ? " [Won at " + DayOf(ms.WonTick, cfg) + "]" : "")
                + (ms.LostTick >= 0 ? " [Lost at " + DayOf(ms.LostTick, cfg) + "]" : ""));
            Console.WriteLine("final state:        clean=" + gm.State.player.cleanCash + " bank=" + gm.BankBalance + " bankInterestPaid=" + gm.BankInterestPaid + " dirty=" + gm.State.player.dirtyCash
                + " sites=" + bot.OwnedSiteCount() + " cities=" + bot.OwnedCities() + " level=" + gm.State.player.level + " xp=" + gm.State.player.xp
                + " respect=" + gm.State.player.respect + " maxHeat=" + bot.MaxHeat() + " maxAuditHeat=" + bot.MaxAuditHeat()
                + " caseWeight=" + gm.CaseWeight + " totalLaundered=" + gm.State.player.totalLaundered + " shells=" + gm.Shells.Count
                + " lieutenants=" + gm.ActiveLieutenantCount() + " crew=" + gm.State.player.underlings.Count
                + " finaleComplete=" + gm.State.player.finaleComplete);
            Console.WriteLine("tributes:           paid=" + ms.TributesPaid + " missed=" + ms.TributesMissed + " (strikes " + gm.State.player.strikes + ")");
            Console.WriteLine("storylets:          offers=" + ms.StoryletOffers + " resolved=" + ms.StoryletsResolved + " distinct=" + ms.StoryletIds.Count
                + " (" + string.Join(",", ms.StoryletIds.ToArray()) + ")");
            List<string> storyCounts = new List<string>();
            for (int i = 0; i < ms.StoryletIds.Count; i++)
            {
                int sc; ms.StoryletCounts.TryGetValue(ms.StoryletIds[i], out sc);
                storyCounts.Add(ms.StoryletIds[i] + "x" + sc);
            }
            Console.WriteLine("storylet counts:    " + string.Join(" ", storyCounts.ToArray())
                + "   never fired: " + NeverFiredStorylets(cat, ms));
            int captures = ms.CityCapturedTick.Count;
            int recipes = gm.State.player.discoveredRecipeIds != null ? gm.State.player.discoveredRecipeIds.Count : 0;
            Console.WriteLine("economy actions:    takeovers=" + ms.Takeovers + " (rebuy/flip-repairs=" + ms.Rebuys + ") sales=" + ms.Sales
                + " recipes=" + recipes + " shells=" + ms.ShellsFormed + " bribes=" + ms.Bribes + " lab=" + ms.LabUpgrades + " convoys=" + ms.ConvoysDispatched);
            int xpCaptures = captures * cfg.xpFirstCityCapture;
            int xpTakeovers = ms.Takeovers * cfg.xpBusinessTakeover;
            int xpSales = ms.Sales * cfg.xpPerSale;
            int xpRecipes = recipes * cfg.xpFirstSaleNewRecipe;
            int xpTribute = ms.TributesPaid * cfg.xpTributeHit;
            int xpShells = ms.ShellsFormed * cfg.xpShellFormed;
            int xpSitDowns = ms.TributeSitDowns * cfg.xpSitDownTribute;
            int xpQuests = ms.QuestsClaimed * cfg.xpQuestClaimed;
            Console.WriteLine("xp composition:     captures " + captures + "x" + cfg.xpFirstCityCapture + " + takeovers " + ms.Takeovers + "x" + cfg.xpBusinessTakeover
                + " + sales " + ms.Sales + "x" + cfg.xpPerSale + " + recipes " + recipes + "x" + cfg.xpFirstSaleNewRecipe + " + tribute " + ms.TributesPaid + "x" + cfg.xpTributeHit
                + " + shells " + ms.ShellsFormed + "x" + cfg.xpShellFormed + " + sit-down tributes " + ms.TributeSitDowns + "x" + cfg.xpSitDownTribute
                + " + quests " + ms.QuestsClaimed + "x" + cfg.xpQuestClaimed + " = "
                + (xpCaptures + xpTakeovers + xpSales + xpRecipes + xpTribute + xpShells + xpSitDowns + xpQuests) + " (actual xp " + gm.State.player.xp + ")");
            Console.WriteLine("crises resolved:    " + ms.CrisesResolved + "   convoys dispatched: " + ms.ConvoysDispatched + "   sit-downs done: " + ms.SitDownsDone + " (tribute " + ms.TributeSitDowns + ")   nemeses defeated: " + ms.StrikesWon
                + "   quests claimed: " + ms.QuestsClaimed);
            Console.WriteLine("min cash observed:  clean " + (minClean == int.MaxValue ? 0 : minClean) + " dirty " + (minDirty == int.MaxValue ? 0 : minDirty) + " (dirty cap now: " + gm.DirtyCashCap() + ")");
            Console.WriteLine("peak values:        heat=" + bot.PeakHeat + " auditHeat=" + bot.PeakAuditHeat + " caseWeight=" + bot.PeakCaseWeight
                + " (thresholds: 1* 40 / 2* 60 / 3* 80 Heat; audit notice 50 / warning 75 / forensic 100; RICO tier 12; ending_fall 18)");

            Console.WriteLine();
            Console.WriteLine("days to capture (ladder order):");
            int ladderCount = EmpireRules.LadderCityCount(cat);
            for (int rank = 0; rank < ladderCount; rank++)
            {
                CityData city = EmpireRules.LadderCity(cat, rank);
                if (city == null) continue;
                long capturedTick;
                bool captured = ms.CityCapturedTick.TryGetValue(city.id, out capturedTick);
                string owned = "controlled now: " + (CityStateIsPlayerOwned(gm.State, city.id) ? "yes" : "no");
                Console.WriteLine("  " + (rank + 1) + ". " + city.id.PadRight(13) + (captured ? "day " + GameClock.DayOf(capturedTick, cfg) : "never captured") + "   (" + owned + ")");
            }
            Console.WriteLine();
            Console.WriteLine("first stall (7 days without a new city or level-up): "
                + (bot.FirstStallTick >= 0 ? "day " + GameClock.DayOf(bot.FirstStallTick, cfg) + " reason: " + bot.FirstStallReason : "never"));
            Console.WriteLine("first stuck (7 days without any new site/city/crew/lieutenant/shell): "
                + (bot.FirstStuckTick >= 0 ? "day " + GameClock.DayOf(bot.FirstStuckTick, cfg) + " reason: " + bot.FirstStuckReason : "never"));
            Console.WriteLine();
            Console.WriteLine("top blockers:");
            List<KeyValuePair<string, int>> blockers = new List<KeyValuePair<string, int>>(bot.BlockerCounts);
            blockers.Sort(delegate (KeyValuePair<string, int> a, KeyValuePair<string, int> b) { return b.Value.CompareTo(a.Value); });
            for (int i = 0; i < blockers.Count && i < 10; i++)
            {
                Console.WriteLine("  " + blockers[i].Value.ToString(CultureInfo.InvariantCulture).PadLeft(5) + "x  " + blockers[i].Key);
            }
            Console.WriteLine();

            // ---------------------------------------------------------------- checks
            Console.WriteLine("=== checks ===");
            Check("no negative clean cash", minClean >= 0, "min clean=" + (minClean == int.MaxValue ? 0 : minClean));
            Check("no negative dirty cash", minDirty >= 0, "min dirty=" + (minDirty == int.MaxValue ? 0 : minDirty));
            Check("sim ran to day " + opt.Days, gm.State.tickIndex >= endTick, "tick=" + gm.State.tickIndex);
            Check("Ashford captured within 30 days", DayAtMost(ms, cfg, "ashford", 30), CaptureDetail(ms, cfg, "ashford", 30));
            Check("Red Mesa (city_b) captured within 45 days", DayAtMost(ms, cfg, "city_b", 45), CaptureDetail(ms, cfg, "city_b", 45));
            Check("Millport captured within 60 days", DayAtMost(ms, cfg, "millport", 60), CaptureDetail(ms, cfg, "millport", 60));
            Check("first lieutenant within 30 days", ms.FirstLieutenantTick >= 0 && GameClock.DayOf(ms.FirstLieutenantTick, cfg) <= 30, DayOf(ms.FirstLieutenantTick, cfg));
            Check("a shell formed within 60 days", ms.FirstShellTick >= 0 && GameClock.DayOf(ms.FirstShellTick, cfg) <= 60, DayOf(ms.FirstShellTick, cfg));
            Check("a sit-down within 60 days", ms.FirstSitDownTick >= 0 && GameClock.DayOf(ms.FirstSitDownTick, cfg) <= 60, DayOf(ms.FirstSitDownTick, cfg));
            Check("storylets exercised (>= 6 offers, >= 4 resolved)", ms.StoryletOffers >= 6 && ms.StoryletsResolved >= 4, ms.StoryletOffers + " offers / " + ms.StoryletsResolved + " resolved");
            Check("an ending reached within 60 days", ms.FirstEndingTick >= 0 && GameClock.DayOf(ms.FirstEndingTick, cfg) <= 60, ms.FirstEndingTick >= 0 ? ms.EndingId + " on " + DayOf(ms.FirstEndingTick, cfg) : "no ending (finaleComplete=" + gm.State.player.finaleComplete + ", caseWeight=" + gm.CaseWeight + ")");
            Check(">= 6 cities captured by day " + opt.Days, CountCaptured(ms) >= 6, CountCaptured(ms) + " of " + ladderCount + " captured");
            Check("all 8 cities captured by day " + opt.Days, CountCaptured(ms) >= ladderCount, CountCaptured(ms) + " of " + ladderCount + " captured");
            Check("no missed tribute", ms.TributesMissed == 0, "missed=" + ms.TributesMissed);

            Console.WriteLine();
            Console.WriteLine("=== timeline ===");
            for (int i = 0; i < ms.Timeline.Count; i++) Console.WriteLine(ms.Timeline[i]);

            Console.WriteLine();
            Console.WriteLine("checks: " + _pass + " passed, " + _fail + " failed");
            if (opt.Strict && _fail > 0) return 1;
            return 0;
        }

        private static string NeverFiredStorylets(WorldCatalog cat, Milestones ms)
        {
            List<string> never = new List<string>();
            for (int i = 0; i < cat.storylets.Count; i++)
            {
                StoryletData d = cat.storylets[i];
                if (d != null && !ms.StoryletIds.Contains(d.id)) never.Add(d.id);
            }
            return never.Count == 0 ? "none" : string.Join(",", never.ToArray());
        }

        private static bool CityStateIsPlayerOwned(WorldState state, string cityId)
        {
            CityState c = state.FindCity(cityId);
            return c != null && c.ownerFactionId == OwnerIds.Player;
        }

        private static int CountCaptured(Milestones ms)
        {
            return ms.CityCapturedTick.Count;
        }

        private static string DayOf(long tick, BalanceConfig cfg)
        {
            if (tick < 0) return "never";
            return "day " + GameClock.DayOf(tick, cfg) + " (tick " + tick + ")";
        }

        private static bool DayAtMost(Milestones ms, BalanceConfig cfg, string cityId, int days)
        {
            long tick;
            if (!ms.CityCapturedTick.TryGetValue(cityId, out tick)) return false;
            return GameClock.DayOf(tick, cfg) <= days;
        }

        private static string CaptureDetail(Milestones ms, BalanceConfig cfg, string cityId, int days)
        {
            long tick;
            if (!ms.CityCapturedTick.TryGetValue(cityId, out tick)) return "never captured";
            return "day " + GameClock.DayOf(tick, cfg) + " (<= " + days + "?)";
        }

        private static void Check(string name, bool ok, string detail)
        {
            if (ok) _pass++; else _fail++;
            Console.WriteLine((ok ? "PASS  " : "FAIL  ") + name + (string.IsNullOrEmpty(detail) ? "" : "   [" + detail + "]"));
        }

        private static string Shorten(string text, int max)
        {
            if (string.IsNullOrEmpty(text)) return "";
            return text.Length <= max ? text : text.Substring(0, max - 1) + "…";
        }

        private static Options ParseArgs(string[] args)
        {
            Options opt = new Options();
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (a == "--days" && i + 1 < args.Length) opt.Days = int.Parse(args[++i], CultureInfo.InvariantCulture);
                else if (a == "--sales" && i + 1 < args.Length) opt.SalesPerDay = int.Parse(args[++i], CultureInfo.InvariantCulture);
                else if (a == "--quality" && i + 1 < args.Length) opt.MixQuality = float.Parse(args[++i], CultureInfo.InvariantCulture);
                else if (a == "--no-mix") opt.MixIngredients = false;
                else if (a == "--table" && i + 1 < args.Length) opt.TableEvery = Math.Max(1, int.Parse(args[++i], CultureInfo.InvariantCulture));
                else if (a == "--strict") opt.Strict = true;
                else if (a == "--verbose") opt.Verbose = true;
            }
            if (opt.Days < 1) opt.Days = 1;
            if (opt.SalesPerDay < 1) opt.SalesPerDay = 1;
            return opt;
        }
    }
}
