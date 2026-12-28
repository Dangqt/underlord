using System;
using System.Collections.Generic;
using System.Reflection;
using Underlord.Core;
using Underlord.Gameplay;
using UnityEngine;

namespace Underlord.Leap2Verifier
{
    public static partial class Tests
    {
        // =================================================================== LabBenchInteractable

        private static void LabBench_OwnedLab_PromptCost_UpgradeLevels_ToMaxed()
        {
            GameManager gm = NewGame();
            Own(gm, "ashford_grow");
            LabBenchInteractable lab = new LabBenchInteractable();
            SetField(lab, "siteId", "ashford_grow");
            List<string> events = new List<string>();
            lab.Upgraded += delegate(string site, int level) { events.Add(site + ":" + level); };

            Check.Equal("ashford_grow", lab.SiteId, "SiteId");
            Check.Equal(0, lab.LabLevel, "starts at Lv 0 (Core default)");
            Check.Equal(3, lab.MaxLevel, "MaxLevel from BalanceConfig.labMaxLevel");
            Check.Equal(150, lab.NextUpgradeCost, "first upgrade cost 150 from BalanceConfig.labUpgradeCosts");
            Check.Equal("Upgrade lab — $150 dirty", lab.GetPromptText(), "prompt Lv 0 -> 1");
            Check.Equal(500, gm.State.player.dirtyCash, "fixture dirty cash");

            lab.Interact();
            Check.True(lab.LastResult.success, "Lv 1 upgrade succeeds");
            Check.Equal("", lab.LastResult.error, "ok result has empty error");
            Check.Equal("", lab.LastError, "no LastError after success");
            Check.Equal(1, lab.LabLevel, "labLevel 1 in state");
            Check.Equal(350, gm.State.player.dirtyCash, "150 charged from dirty cash");
            Check.Seq(new[] { "ashford_grow:1" }, events, "Upgraded(siteId, 1)");
            Check.Equal("Upgrade lab — $350 dirty", lab.GetPromptText(), "prompt Lv 1 -> 2");
            Check.Equal(350, lab.NextUpgradeCost, "next cost 350");

            lab.Interact();
            Check.True(lab.LastResult.success, "Lv 2 upgrade succeeds");
            Check.Equal(2, lab.LabLevel, "labLevel 2");
            Check.Equal(0, gm.State.player.dirtyCash, "150 + 350 charged");
            Check.Equal("Upgrade lab — $700 dirty", lab.GetPromptText(), "prompt Lv 2 -> 3");
            Check.Equal(700, lab.NextUpgradeCost, "next cost 700");

            lab.Interact();
            Check.False(lab.LastResult.success, "Lv 3 upgrade refused with $0");
            Check.Equal("insufficient dirty cash: need $700, have $0", lab.LastError, "Core's cash error surfaced");
            Check.Equal("insufficient dirty cash: need $700, have $0", lab.LastResult.error, "LastResult carries the same error");
            Check.Equal(2, lab.LabLevel, "level unchanged on refusal");
            Check.Seq(new[] { "ashford_grow:1", "ashford_grow:2" }, events, "no Upgraded on refusal");
            Check.Equal("Upgrade lab — $700 dirty", lab.GetPromptText(), "prompt unchanged after refusal");

            gm.AddDirtyCash(700);
            lab.Interact();
            Check.True(lab.LastResult.success, "Lv 3 upgrade succeeds once funded");
            Check.Equal(3, lab.LabLevel, "labLevel 3");
            Check.Equal(0, gm.State.player.dirtyCash, "700 charged");
            Check.Seq(new[] { "ashford_grow:1", "ashford_grow:2", "ashford_grow:3" }, events, "three Upgraded events");
            Check.Equal("Lab — maxed (Lv 3)", lab.GetPromptText(), "maxed prompt");
            Check.Equal(-1, lab.NextUpgradeCost, "no next cost when maxed");

            lab.Interact();
            Check.False(lab.LastResult.success, "maxed upgrade refused");
            Check.Equal("lab already at max level (3)", lab.LastError, "Core's max-level error");
            Check.Equal(3, events.Count, "still three Upgraded events");
            Check.Equal("Lab — maxed (Lv 3)", lab.GetPromptText(), "still maxed prompt");
        }

        private static void LabBench_NotOwned_NotLab_Unknown_EmptySite()
        {
            GameManager gm = NewGame();
            List<string> events = new List<string>();

            // owned by nobody yet (neutral)
            LabBenchInteractable neutral = new LabBenchInteractable();
            SetField(neutral, "siteId", "ashford_grow");
            neutral.Upgraded += delegate(string s, int l) { events.Add(s); };
            Check.Equal("Not your site", neutral.GetPromptText(), "neutral site prompt");
            Check.Equal(-1, neutral.NextUpgradeCost, "no upgrade cost for a site you do not own");
            neutral.Interact();
            Check.False(neutral.LastResult.success, "neutral site refused");
            Check.Equal("not owned: 'ashford_grow'", neutral.LastError, "Core's not-owned error");
            Check.Equal(0, gm.State.FindBusiness("ashford_grow", out _).labLevel, "level unchanged");

            // owned by a rival faction
            gm.State.FindBusiness("ashford_grow", out _).owner = "reds";
            Check.Equal("Not your site", neutral.GetPromptText(), "faction-owned site prompt");
            neutral.Interact();
            Check.Equal("not owned: 'ashford_grow'", neutral.LastError, "faction-owned refused the same way");

            // owned, but a non-lab kind (dive_bar, hasLab false)
            Own(gm, "ashford_spur");
            LabBenchInteractable notLab = new LabBenchInteractable();
            SetField(notLab, "siteId", "ashford_spur");
            notLab.Upgraded += delegate(string s, int l) { events.Add(s); };
            Check.Equal("Not a lab site", notLab.GetPromptText(), "non-lab kind prompt");
            Check.Equal(-1, notLab.NextUpgradeCost, "no cost for a non-lab site");
            notLab.Interact();
            Check.False(notLab.LastResult.success, "non-lab kind refused");
            Check.Equal("site has no lab: 'ashford_spur'", notLab.LastError, "Core's no-lab error");

            // unknown site id
            LabBenchInteractable unknown = new LabBenchInteractable();
            SetField(unknown, "siteId", "ghost");
            Check.Equal("Not your site", unknown.GetPromptText(), "unknown site prompt");
            unknown.Interact();
            Check.Equal("unknown site: 'ghost'", unknown.LastError, "Core's unknown-site error");

            // empty site id
            LabBenchInteractable empty = new LabBenchInteractable();
            Check.Equal("", empty.GetPromptText(), "empty siteId prompt");
            empty.Interact();
            Check.False(empty.LastResult.success, "empty siteId refused locally");
            Check.Equal("no site assigned", empty.LastError, "empty siteId LastError");
            Check.Equal(0, events.Count, "no Upgraded events from any refusal");
        }

        private static void LabBench_NoGame_And_MinigameGuard()
        {
            LabBenchInteractable lab = new LabBenchInteractable();
            SetField(lab, "siteId", "ashford_grow");
            // no GameManager at all
            Check.Equal("", lab.GetPromptText(), "no game -> no prompt");
            lab.Interact();
            Check.False(lab.LastResult.success, "no game refused");
            Check.Equal("no active game", lab.LastError, "no game LastError");

            GameManager gm = NewGame();
            Own(gm, "ashford_grow");
            Check.Equal("Upgrade lab — $150 dirty", lab.GetPromptText(), "prompt with game");
            Check.Equal("no active game", lab.LastError, "LastError from the earlier refusal stays until the next Interact");

            MinigameDirector.IsActive = true;
            Check.Equal("", lab.GetPromptText(), "minigame hides the prompt");
            lab.Interact();
            Check.Equal(0, gm.State.FindBusiness("ashford_grow", out _).labLevel, "Interact is a no-op during a minigame");
            Check.Equal(500, gm.State.player.dirtyCash, "no money moved during a minigame");
            MinigameDirector.IsActive = false;
            Check.Equal("Upgrade lab — $150 dirty", lab.GetPromptText(), "prompt returns after the minigame");
        }

        // =================================================================== CivicDeskInteractable

        private static void CivicDesk_Sheriff_PromptBribe_Interact_Cooldown_Friendly()
        {
            GameManager gm = NewGame();
            CivicDeskInteractable desk = new CivicDeskInteractable(); // defaults: cityId "", pillarId "sheriff"
            Check.Equal("", desk.CityId, "default cityId empty (current city)");
            Check.Equal("sheriff", desk.PillarId, "default pillarId sheriff");
            Check.Equal("Sheriff", desk.PillarName, "default PillarName");
            List<string> events = new List<string>();
            desk.Bribed += delegate(string c, string p, int f) { events.Add(c + ":" + p + ":" + f); };

            Check.Equal("Bribe the Sheriff — $100", desk.GetPromptText(), "favor 0 prompt (cost 100 from BalanceConfig.pillarBribeCost)");
            desk.Interact();
            Check.True(desk.LastResult.success, "bribe succeeds");
            Check.Equal("", desk.LastError, "no LastError after success");
            Check.Equal(25, Pillar(gm, "ashford", "sheriff").favor, "favor +25");
            Check.Equal("cold", Pillar(gm, "ashford", "sheriff").state, "still cold at 25");
            Check.Equal(400, gm.State.player.dirtyCash, "100 dirty charged");
            Check.Seq(new[] { "ashford:sheriff:25" }, events, "Bribed(ashford, sheriff, 25)");
            Check.Equal("Bribe the Sheriff — $100", desk.GetPromptText(), "favor 25 prompt");

            // immediate second bribe: Core cooldown refuses, nothing spent
            desk.Interact();
            Check.False(desk.LastResult.success, "cooldown refusal");
            Check.Equal("cooldown: 24 ticks left", desk.LastError, "Core's cooldown message");
            Check.Equal(25, Pillar(gm, "ashford", "sheriff").favor, "favor unchanged on cooldown");
            Check.Equal(400, gm.State.player.dirtyCash, "nothing spent on cooldown");
            Check.Equal(1, events.Count, "no Bribed event on cooldown");

            // cooldown over (receipts 7 + 24 = tick 31): second bribe reaches the friendly threshold
            gm.State.tickIndex += 24;
            desk.Interact();
            Check.True(desk.LastResult.success, "bribe after cooldown succeeds");
            Check.Equal(50, Pillar(gm, "ashford", "sheriff").favor, "favor 50");
            Check.Equal("friendly", Pillar(gm, "ashford", "sheriff").state, "friendly at threshold 50");
            Check.Equal(300, gm.State.player.dirtyCash, "second 100 charged");
            Check.Seq(new[] { "ashford:sheriff:25", "ashford:sheriff:50" }, events, "second Bribed event");
            Check.Equal("Bribe the Sheriff — in your pocket", desk.GetPromptText(), "favor >= 50 -> in your pocket");
        }

        private static void CivicDesk_AllPillars_Names_Override_ExplicitCity()
        {
            GameManager gm = NewGame();
            string[] ids = { "sheriff", "judge", "mayor", "union_boss" };
            string[] names = { "Sheriff", "Judge", "Mayor", "Union Boss" };
            for (int i = 0; i < ids.Length; i++)
            {
                CivicDeskInteractable desk = new CivicDeskInteractable();
                SetField(desk, "pillarId", ids[i]);
                Check.Equal(names[i], desk.PillarName, "PillarName " + ids[i]);
                Check.Equal("Bribe the " + names[i] + " — $100", desk.GetPromptText(), "prompt " + ids[i]);
            }

            CivicDeskInteractable boss = new CivicDeskInteractable();
            SetField(boss, "pillarId", "union_boss");
            SetField(boss, "pillarDisplayName", "Boss");
            Check.Equal("Boss", boss.PillarName, "display name override");
            Check.Equal("Bribe the Boss — $100", boss.GetPromptText(), "override prompt");
            Pillar(gm, "ashford", "union_boss").favor = 50;
            Check.Equal("Bribe the Boss — in your pocket", boss.GetPromptText(), "override prompt when friendly");

            // explicit city: bribes red mesa's judge, not ashford's
            CivicDeskInteractable redJudge = new CivicDeskInteractable();
            SetField(redJudge, "cityId", "redmesa");
            SetField(redJudge, "pillarId", "judge");
            List<string> events = new List<string>();
            redJudge.Bribed += delegate(string c, string p, int f) { events.Add(c + ":" + p + ":" + f); };
            Check.Equal("Bribe the Judge — $100", redJudge.GetPromptText(), "explicit city prompt");
            redJudge.Interact();
            Check.True(redJudge.LastResult.success, "red mesa judge bribe succeeds");
            Check.Equal(25, Pillar(gm, "redmesa", "judge").favor, "red mesa judge favor 25");
            Check.Equal(0, Pillar(gm, "ashford", "judge").favor, "ashford judge untouched");
            Check.Seq(new[] { "redmesa:judge:25" }, events, "Bribed(redmesa, judge, 25)");
            Pillar(gm, "redmesa", "judge").favor = 50;
            Check.Equal("Bribe the Judge — in your pocket", redJudge.GetPromptText(), "red mesa judge friendly prompt");
        }

        private static void CivicDesk_Failures_UnknownCity_Pillar_NoCash_NoGame()
        {
            GameManager gm = NewGame();
            List<string> events = new List<string>();

            CivicDeskInteractable unknownCity = new CivicDeskInteractable();
            SetField(unknownCity, "cityId", "atlantis");
            unknownCity.Bribed += delegate(string c, string p, int f) { events.Add(c); };
            Check.Equal("", unknownCity.GetPromptText(), "unknown city -> no prompt");
            unknownCity.Interact();
            Check.False(unknownCity.LastResult.success, "unknown city refused");
            Check.Equal("unknown city: 'atlantis'", unknownCity.LastError, "Core's unknown-city error");

            CivicDeskInteractable unknownPillar = new CivicDeskInteractable();
            SetField(unknownPillar, "pillarId", "king");
            unknownPillar.Bribed += delegate(string c, string p, int f) { events.Add(c); };
            Check.Equal("", unknownPillar.GetPromptText(), "unknown pillar -> no prompt");
            unknownPillar.Interact();
            Check.Equal("unknown pillar: 'king'", unknownPillar.LastError, "Core's unknown-pillar error");

            CivicDeskInteractable emptyPillar = new CivicDeskInteractable();
            SetField(emptyPillar, "pillarId", "");
            Check.Equal("", emptyPillar.GetPromptText(), "empty pillarId -> no prompt");
            emptyPillar.Interact();
            Check.Equal("no pillar assigned", emptyPillar.LastError, "empty pillarId LastError");
            Check.False(emptyPillar.LastResult.success, "empty pillarId refused locally");

            gm.State.player.dirtyCash = 10;
            CivicDeskInteractable mayor = new CivicDeskInteractable();
            SetField(mayor, "pillarId", "mayor");
            mayor.Bribed += delegate(string c, string p, int f) { events.Add(c); };
            Check.Equal("Bribe the Mayor — $100", mayor.GetPromptText(), "prompt regardless of cash");
            mayor.Interact();
            Check.False(mayor.LastResult.success, "short cash refused");
            Check.Equal("insufficient dirty cash: need $100, have $10", mayor.LastError, "Core's cash error");
            Check.Equal(0, Pillar(gm, "ashford", "mayor").favor, "favor unchanged when short");
            Check.Equal(0, events.Count, "no Bribed event from refusals");

            SetInstance(null);
            Check.Equal("", mayor.GetPromptText(), "no game -> no prompt");
            mayor.Interact();
            Check.Equal("no active game", mayor.LastError, "no game LastError");
            Check.False(mayor.LastResult.success, "no game refused");

            gm = NewGame();
            Check.Equal("Bribe the Mayor — $100", mayor.GetPromptText(), "prompt back with a game");
            MinigameDirector.IsActive = true;
            Check.Equal("", mayor.GetPromptText(), "minigame hides prompt");
            mayor.Interact();
            Check.Equal(0, Pillar(gm, "ashford", "mayor").favor, "minigame Interact is a no-op");
            MinigameDirector.IsActive = false;
        }

        // =================================================================== ConvoyBoardInteractable

        private static void ConvoyBoard_DefaultPrompt_Dispatch_FromCrate_Snapshot()
        {
            GameManager gm = NewGame();
            CityState ashford = gm.State.FindCity("ashford");
            BottleStocks.Add(ashford.crate, "herb", 100, 6);
            ConvoyBoardInteractable board = new ConvoyBoardInteractable(); // defaults: from/to/product "", units 4
            Check.Equal(4, board.Units, "default units 4");
            Check.Equal("", board.ProductId, "default productId empty (auto)");
            Check.Equal(0, board.ActiveConvoys().Count, "no convoys yet");
            List<string> events = new List<string>();
            board.Dispatched += delegate(string id) { events.Add(id); };

            Check.Equal("Dispatch 4 Herb to Red Mesa — ETA 2h", board.GetPromptText(), "default prompt: current city -> first neighbour, auto product");

            long tick = gm.State.tickIndex;
            board.Interact();
            Check.True(board.LastResult.success, "dispatch succeeds");
            Check.Equal("", board.LastError, "no LastError after success");
            Check.Equal("", board.LastResult.error, "ok result error empty");
            Check.Equal(2, ConvoyRules.UnitsOf(ashford.crate, "herb"), "4 of 6 herb units left the source crate");
            Check.Equal(1, gm.State.player.convoys.Count, "one convoy in PlayerProgress.convoys");
            ConvoyState c = gm.State.player.convoys[0];
            Check.Equal("convoy_1", c.id, "convoy id");
            Check.Equal("herb", c.productId, "convoy product");
            Check.Equal(4, c.units, "convoy units");
            Check.Equal("ashford", c.fromCityId, "convoy from");
            Check.Equal("redmesa", c.toCityId, "convoy to");
            Check.Equal(tick, c.departTick, "departTick = tickIndex");
            Check.Equal(tick + 2, c.arriveTick, "arriveTick = tick + 2 (hops 1 * travelTicks 2)");
            Check.Equal(ConvoyStatuses.EnRoute, c.status, "status en_route");
            Check.Seq(new[] { "convoy_1" }, events, "Dispatched(convoy_1)");

            IReadOnlyList<ConvoyState> snapshot = board.ActiveConvoys();
            Check.Equal(1, snapshot.Count, "ActiveConvoys sees the en_route convoy");
            Check.Equal("convoy_1", snapshot[0].id, "snapshot id");
            Check.Equal("herb", snapshot[0].productId, "snapshot product");
            Check.Equal(4, snapshot[0].units, "snapshot units");
            Check.Equal("ashford", snapshot[0].fromCityId, "snapshot from");
            Check.Equal("redmesa", snapshot[0].toCityId, "snapshot to");
            Check.Equal(tick, snapshot[0].departTick, "snapshot departTick");
            Check.Equal(tick + 2, snapshot[0].arriveTick, "snapshot arriveTick");
            Check.Equal(ConvoyStatuses.EnRoute, snapshot[0].status, "snapshot status");
            snapshot[0].units = 99;
            snapshot[0].status = "hacked";
            Check.Equal(4, gm.State.player.convoys[0].units, "snapshot is a copy: mutating it leaves state untouched");
            Check.Equal(ConvoyStatuses.EnRoute, gm.State.player.convoys[0].status, "snapshot status mutation does not leak");
            Check.False(ReferenceEquals(snapshot, board.ActiveConvoys()), "each ActiveConvoys() call returns a new list");

            // second press: only 2 herb left in the crate -> Core refuses, nothing moves
            Check.Equal("Dispatch 4 Herb to Red Mesa — ETA 2h", board.GetPromptText(), "prompt still offers 4 Herb");
            board.Interact();
            Check.False(board.LastResult.success, "second dispatch refused (crate has 2)");
            Check.Equal("not enough 'herb' in 'ashford' crate: need 4, have 2", board.LastError, "Core's crate-stock error");
            Check.Seq(new[] { "convoy_1" }, events, "no Dispatched event on refusal");
            Check.Equal(2, ConvoyRules.UnitsOf(ashford.crate, "herb"), "crate unchanged on refusal");
            Check.Equal(1, gm.State.player.convoys.Count, "still one convoy");
        }

        private static void ConvoyBoard_ExplicitFields_AutoProduct_NoRoute_Units_Errors()
        {
            // explicit from/to/product/units
            GameManager gm = NewGame();
            CityState ashford = gm.State.FindCity("ashford");
            BottleStocks.Add(ashford.crate, "herb", 100, 3);
            BottleStocks.Add(ashford.crate, "bourbon", 100, 5);
            ConvoyBoardInteractable board = new ConvoyBoardInteractable();
            SetField(board, "fromCityId", "ashford");
            SetField(board, "toCityId", "redmesa");
            SetField(board, "productId", "bourbon");
            SetField(board, "units", 2);
            Check.Equal("Dispatch 2 Bourbon to Red Mesa — ETA 2h", board.GetPromptText(), "explicit fields prompt");
            board.Interact();
            Check.True(board.LastResult.success, "explicit dispatch succeeds");
            Check.Equal(3, ConvoyRules.UnitsOf(ashford.crate, "bourbon"), "2 of 5 bourbon left the crate");
            Check.Equal(3, ConvoyRules.UnitsOf(ashford.crate, "herb"), "herb untouched");
            Check.Equal("bourbon", gm.State.player.convoys[0].productId, "convoy product = bourbon");
            Check.Equal(2, gm.State.player.convoys[0].units, "convoy units = 2");

            // auto product: crate holds only bourbon -> picks bourbon (first product WITH units)
            gm = NewGame();
            ashford = gm.State.FindCity("ashford");
            BottleStocks.Add(ashford.crate, "bourbon", 100, 5);
            board = new ConvoyBoardInteractable();
            Check.Equal("Dispatch 4 Bourbon to Red Mesa — ETA 2h", board.GetPromptText(), "auto product: first product with crate units");

            // auto product with an empty crate -> first catalog product
            gm = NewGame();
            board = new ConvoyBoardInteractable();
            Check.Equal("Dispatch 4 Herb to Red Mesa — ETA 2h", board.GetPromptText(), "auto product: empty crate -> first catalog product");
            board.Interact();
            Check.False(board.LastResult.success, "empty crate dispatch refused");
            Check.Equal("not enough 'herb' in 'ashford' crate: need 4, have 0", board.LastError, "Core's crate-stock error (0)");

            // units 0: refused locally before Core
            gm = NewGame();
            ashford = gm.State.FindCity("ashford");
            BottleStocks.Add(ashford.crate, "herb", 100, 9);
            board = new ConvoyBoardInteractable();
            SetField(board, "units", 0);
            Check.Equal("Dispatch 0 Herb to Red Mesa — ETA 2h", board.GetPromptText(), "prompt shows 0 units");
            board.Interact();
            Check.False(board.LastResult.success, "units 0 refused");
            Check.Equal("units must be at least 1", board.LastError, "units 0 LastError");
            Check.Equal(9, ConvoyRules.UnitsOf(ashford.crate, "herb"), "crate untouched");
            Check.Equal(0, gm.State.player.convoys.Count, "no convoy created");

            // unreachable destination -> NoRoute prompt, Core's no-route error
            board = new ConvoyBoardInteractable();
            SetField(board, "toCityId", "farcity");
            Check.Equal("No route to Far City", board.GetPromptText(), "unreachable destination prompt");
            board.Interact();
            Check.False(board.LastResult.success, "unreachable dispatch refused");
            Check.Equal("no route from 'ashford' to 'farcity'", board.LastError, "Core's no-route error");

            // unknown destination -> No route prompt (label falls back to the id), Core's unknown-city error
            board = new ConvoyBoardInteractable();
            SetField(board, "toCityId", "nowhere");
            Check.Equal("No route to nowhere", board.GetPromptText(), "unknown destination prompt");
            board.Interact();
            Check.Equal("unknown city: 'nowhere'", board.LastError, "Core's unknown-city error");

            // source city with no neighbours + empty toCityId -> no resolvable destination
            board = new ConvoyBoardInteractable();
            SetField(board, "fromCityId", "farcity");
            Check.Equal("", board.GetPromptText(), "source without neighbours -> no prompt");
            board.Interact();
            Check.Equal("no destination city", board.LastError, "no destination LastError");
            Check.False(board.LastResult.success, "no destination refused locally");

            // unknown source with empty toCityId -> same no-destination path
            board = new ConvoyBoardInteractable();
            SetField(board, "fromCityId", "nowhere");
            Check.Equal("", board.GetPromptText(), "unknown source with empty toCityId -> no prompt");
            board.Interact();
            Check.Equal("no destination city", board.LastError, "unknown source LastError");

            // explicit unknown product -> label falls back to id, Core refuses
            board = new ConvoyBoardInteractable();
            SetField(board, "productId", "caviar");
            Check.Equal("Dispatch 4 caviar to Red Mesa — ETA 2h", board.GetPromptText(), "unknown product label falls back to its id");
            board.Interact();
            Check.Equal("unknown product: 'caviar'", board.LastError, "Core's unknown-product error");

            // explicit unknown source city -> Core's unknown-city message
            gm = NewGame();
            board = new ConvoyBoardInteractable();
            SetField(board, "fromCityId", "nowhere");
            SetField(board, "toCityId", "redmesa");
            board.Interact();
            Check.Equal("unknown city: 'nowhere'", board.LastError, "unknown source city error from Core");

            // empty product catalog and auto product -> no prompt / no product selected
            WorldCatalog catalog = NewCatalog();
            catalog.products.Clear();
            foreach (CityState city in gm.State.cities) city.marketDemand.Clear();
            gm = new GameManager(NewConfig(), catalog);
            gm.NewGame();
            board = new ConvoyBoardInteractable();
            Check.Equal("", board.GetPromptText(), "no products in catalog -> no prompt");
            board.Interact();
            Check.Equal("no product selected", board.LastError, "no product LastError");
        }

        private static void ConvoyBoard_ActiveConvoys_EnRouteOnly_Copies_NoGame_Minigame()
        {
            GameManager gm = NewGame();
            CityState ashford = gm.State.FindCity("ashford");
            BottleStocks.Add(ashford.crate, "herb", 100, 6);
            ConvoyBoardInteractable board = new ConvoyBoardInteractable();
            board.Interact();
            Check.True(board.LastResult.success, "first dispatch ok");
            gm.State.player.convoys.Add(new ConvoyState { id = "convoy_2", productId = "herb", units = 1, fromCityId = "ashford", toCityId = "redmesa", status = ConvoyStatuses.Arrived });
            gm.State.player.convoys.Add(new ConvoyState { id = "convoy_3", productId = "herb", units = 2, fromCityId = "ashford", toCityId = "redmesa", status = ConvoyStatuses.Intercepted });
            gm.State.player.convoys.Add(null);
            IReadOnlyList<ConvoyState> active = board.ActiveConvoys();
            Check.Equal(1, active.Count, "only en_route convoys in the snapshot");
            Check.Equal("convoy_1", active[0].id, "the en_route one is convoy_1");

            // minigame guard: prompt hidden, Interact no-op
            gm.State.player.convoys.RemoveRange(1, 3);
            BottleStocks.Add(ashford.crate, "herb", 100, 4);
            MinigameDirector.IsActive = true;
            Check.Equal("", board.GetPromptText(), "minigame hides the convoy prompt");
            board.Interact();
            Check.Equal(1, gm.State.player.convoys.Count, "no dispatch during a minigame");
            Check.Equal(6, ConvoyRules.UnitsOf(ashford.crate, "herb"), "crate untouched during a minigame (6 left of 6 + 4 - 4)");
            MinigameDirector.IsActive = false;

            // no game
            SetInstance(null);
            Check.Equal("", board.GetPromptText(), "no game -> no prompt");
            board.Interact();
            Check.Equal("no active game", board.LastError, "no game LastError");
            Check.False(board.LastResult.success, "no game refused");
            Check.Equal(0, board.ActiveConvoys().Count, "no game -> empty snapshot");
        }

        // =================================================================== MarketBoardInteractable

        private static void MarketBoard_Prompt_Refresh_Lines_And_ReadOnly()
        {
            GameManager gm = NewGame();
            MarketBoardInteractable board = new MarketBoardInteractable();
            int refreshed = 0;
            board.Refreshed += delegate { refreshed++; };
            Check.Equal("", board.CityId, "default cityId empty (current city)");
            Check.Equal("Check market demand", board.GetPromptText(), "prompt");
            Check.Equal(0, board.SummaryLines.Length, "no lines before the first refresh");
            Check.Equal("", board.LastCityId, "no LastCityId before the first refresh");
            Check.Equal("", board.LastError, "no LastError before the first refresh");

            long tickBefore = gm.State.tickIndex;
            int dirtyBefore = gm.State.player.dirtyCash;
            int cleanBefore = gm.State.player.cleanCash;
            board.Interact();
            Check.Equal(1, refreshed, "Refreshed raised once");
            Check.Equal(0, Debug.Warnings.Count + Debug.Errors.Count, "no logs");
            Check.Equal("", board.LastError, "no LastError on a good refresh");
            Check.Equal("ashford", board.LastCityId, "LastCityId = current city");
            Check.Seq(new[] { "Herb • 0%", "Bourbon • 0%" }, board.SummaryLines, "catalog order, neutral 0% lines");

            // market board is read-only
            Check.Equal(tickBefore, gm.State.tickIndex, "tickIndex untouched");
            Check.Equal(dirtyBefore, gm.State.player.dirtyCash, "dirty cash untouched");
            Check.Equal(cleanBefore, gm.State.player.cleanCash, "clean cash untouched");
            Check.Equal(1f, MarketRules.ModifierFor(gm.State, "ashford", "herb"), "herb modifier untouched");
            Check.Equal(1f, MarketRules.ModifierFor(gm.State, "ashford", "bourbon"), "bourbon modifier untouched");

            SetDemand(gm, "ashford", "herb", 1.12f);
            SetDemand(gm, "ashford", "bourbon", 0.88f);
            board.Interact();
            Check.Equal(2, refreshed, "Refreshed raised again");
            Check.Seq(new[] { "Herb ▲ +12%", "Bourbon ▼ -12%" }, board.SummaryLines, "up/down lines");

            SetDemand(gm, "ashford", "herb", 1.125f);
            SetDemand(gm, "ashford", "bourbon", 0.996f);
            board.Refresh();
            Check.Equal(3, refreshed, "public Refresh() also raises Refreshed");
            Check.Seq(new[] { "Herb ▲ +13%", "Bourbon • 0%" }, board.SummaryLines, "rounding away from zero + neutral");
            Check.Equal(1.125f, MarketRules.ModifierFor(gm.State, "ashford", "herb"), "refresh reads, never writes the modifier");
            board.Interact();
            Check.Seq(new[] { "Herb ▲ +13%", "Bourbon • 0%" }, board.SummaryLines, "Interact == Refresh");
        }

        private static void MarketBoard_ExplicitCity_Unknown_NoGame_Minigame()
        {
            GameManager gm = NewGame();
            SetDemand(gm, "ashford", "herb", 0.80f);
            SetDemand(gm, "redmesa", "herb", 1.30f);
            SetDemand(gm, "redmesa", "bourbon", 0.75f);
            MarketBoardInteractable board = new MarketBoardInteractable();
            SetField(board, "cityId", "redmesa");
            int refreshed = 0;
            board.Refreshed += delegate { refreshed++; };
            board.Interact();
            Check.Equal("redmesa", board.LastCityId, "explicit city read");
            Check.Seq(new[] { "Herb ▲ +30%", "Bourbon ▼ -25%" }, board.SummaryLines, "explicit city lines");
            Check.Equal("", board.LastError, "good refresh");
            Check.Equal(1, refreshed, "Refreshed once");

            MarketBoardInteractable unknown = new MarketBoardInteractable();
            SetField(unknown, "cityId", "atlantis");
            int unknownRefreshed = 0;
            unknown.Refreshed += delegate { unknownRefreshed++; };
            Check.Equal("Check market demand", unknown.GetPromptText(), "prompt still shows for an unknown city");
            unknown.Interact();
            Check.Equal(0, unknown.SummaryLines.Length, "unknown city -> no lines");
            Check.Equal("unknown city: 'atlantis'", unknown.LastError, "unknown city LastError");
            Check.Equal("atlantis", unknown.LastCityId, "LastCityId records the attempted city");
            Check.Equal(1, unknownRefreshed, "Refreshed raised even on an unknown city");

            unknown.Interact();
            Check.Equal(2, unknownRefreshed, "Refreshed raised on every refresh");
            Check.Equal(0, unknown.SummaryLines.Length, "still no lines");
            Check.Equal("unknown city: 'atlantis'", unknown.LastError, "error repeats");

            MinigameDirector.IsActive = true;
            Check.Equal("", board.GetPromptText(), "minigame hides the prompt");
            int before = refreshed;
            board.Interact();
            Check.Equal(before, refreshed, "no refresh during a minigame");
            MinigameDirector.IsActive = false;

            SetInstance(null);
            Check.Equal("", board.GetPromptText(), "no game -> no prompt");
            board.Interact();
            Check.Equal("no active game", board.LastError, "no game LastError");
            Check.Equal(0, board.SummaryLines.Length, "no game -> no lines");
            Check.Equal(before + 1, refreshed, "Refreshed raised once on a no-game refresh");
            Check.Equal("", board.LastCityId, "no LastCityId on a no-game refresh");
        }

        // =================================================================== WiretapInteractable

        private static void Wiretap_Prompt_Place_Active_Expiry_ShortCash_Extend()
        {
            GameManager gm = NewGame();
            CityState ashford = gm.State.FindCity("ashford");
            WiretapInteractable wiretap = new WiretapInteractable(); // default cityId "" = current city
            List<string> events = new List<string>();
            wiretap.Placed += delegate(string city, long until) { events.Add(city + ":" + until); };
            Check.Equal(200, gm.State.player.cleanCash, "fixture clean cash");
            Check.Equal(0L, ashford.wiretapUntilTick, "no wiretap yet");
            Check.Equal("Place wiretap — $150 clean (3 d)", wiretap.GetPromptText(), "idle prompt (cost/duration from BalanceConfig)");

            long tick = gm.State.tickIndex;
            wiretap.Interact();
            Check.True(wiretap.LastResult.success, "wiretap placed");
            Check.Equal("", wiretap.LastError, "no LastError after success");
            Check.Equal(50, gm.State.player.cleanCash, "150 clean charged");
            Check.Equal(tick + 72, ashford.wiretapUntilTick, "wiretapUntilTick = tick + 72");
            Check.Seq(new[] { "ashford:" + (tick + 72) }, events, "Placed(ashford, untilTick)");
            Check.Equal("Wiretap active — 72h left", wiretap.GetPromptText(), "active prompt");

            gm.State.tickIndex += 10;
            Check.Equal("Wiretap active — 62h left", wiretap.GetPromptText(), "hours left after 10 ticks");

            // insufficient clean cash: refused by Core, window untouched
            gm.State.tickIndex = ashford.wiretapUntilTick; // active window over at the boundary tick
            Check.Equal("Place wiretap — $150 clean (3 d)", wiretap.GetPromptText(), "expired at tick == wiretapUntilTick");
            wiretap.Interact();
            Check.False(wiretap.LastResult.success, "short clean cash refused");
            Check.Equal("insufficient clean cash: need $150, have $50", wiretap.LastError, "Core's clean-cash error");
            Check.Equal(ashford.wiretapUntilTick, gm.State.tickIndex, "wiretapUntilTick unchanged on refusal");
            Check.Equal(1, events.Count, "no Placed event on refusal");
            Check.Equal(50, gm.State.player.cleanCash, "clean cash unchanged on refusal");

            // extension: placing while active moves the end tick forward (never shortens)
            gm.State.player.cleanCash = 300;
            long oldUntil = ashford.wiretapUntilTick;
            gm.State.tickIndex = oldUntil - 10;
            Check.Equal("Wiretap active — 10h left", wiretap.GetPromptText(), "10h left before the extension");
            wiretap.Interact();
            Check.True(wiretap.LastResult.success, "extension succeeds");
            long expectedUntil = (oldUntil - 10) + 72;
            Check.Equal(expectedUntil, ashford.wiretapUntilTick, "window extended to tick + 72");
            Check.True(ashford.wiretapUntilTick > oldUntil, "extension only moves forward");
            Check.Equal(150, gm.State.player.cleanCash, "150 clean charged for the extension");
            Check.Equal("ashford:" + expectedUntil, events[1], "second Placed event carries the new end tick");
            Check.Equal("Wiretap active — 72h left", wiretap.GetPromptText(), "active prompt after extension");
        }

        private static void Wiretap_ExplicitCity_DurationVariants_Unknown_NoGame_Minigame()
        {
            // explicit city
            GameManager gm = NewGame();
            WiretapInteractable wiretap = new WiretapInteractable();
            SetField(wiretap, "cityId", "redmesa");
            Check.Equal("Place wiretap — $150 clean (3 d)", wiretap.GetPromptText(), "explicit city prompt");
            wiretap.Interact();
            Check.True(wiretap.LastResult.success, "red mesa wiretap placed");
            Check.Equal(gm.State.tickIndex + 72, gm.State.FindCity("redmesa").wiretapUntilTick, "red mesa window set");
            Check.Equal(0L, gm.State.FindCity("ashford").wiretapUntilTick, "ashford untouched");
            Check.Equal("Wiretap active — 72h left", wiretap.GetPromptText(), "red mesa active prompt");

            // unknown city
            WiretapInteractable unknown = new WiretapInteractable();
            SetField(unknown, "cityId", "atlantis");
            Check.Equal("", unknown.GetPromptText(), "unknown city -> no prompt");
            unknown.Interact();
            Check.False(unknown.LastResult.success, "unknown city refused");
            Check.Equal("unknown city: 'atlantis'", unknown.LastError, "Core's unknown-city error");

            // no game
            WiretapInteractable plain = new WiretapInteractable();
            SetInstance(null);
            Check.Equal("", plain.GetPromptText(), "no game -> no prompt");
            plain.Interact();
            Check.Equal("no active game", plain.LastError, "no game LastError");
            Check.False(plain.LastResult.success, "no game refused");

            // minigame guard
            gm = NewGame();
            Check.Equal("Place wiretap — $150 clean (3 d)", plain.GetPromptText(), "prompt back with a game");
            MinigameDirector.IsActive = true;
            Check.Equal("", plain.GetPromptText(), "minigame hides the prompt");
            plain.Interact();
            Check.Equal(0L, gm.State.FindCity("ashford").wiretapUntilTick, "no wiretap placed during a minigame");
            Check.Equal(200, gm.State.player.cleanCash, "no clean cash spent during a minigame");
            MinigameDirector.IsActive = false;

            // duration variants come from BalanceConfig (not hardcoded)
            BalanceConfig cfg = NewConfig();
            cfg.wiretapDurationTicks = 30;
            gm = NewGame(cfg);
            WiretapInteractable v = new WiretapInteractable();
            Check.Equal("Place wiretap — $150 clean (30h)", v.GetPromptText(), "30 ticks -> (30h)");
            cfg = NewConfig();
            cfg.ticksPerHour = 4;
            cfg.wiretapDurationTicks = 72;
            gm = NewGame(cfg);
            Check.Equal("Place wiretap — $150 clean (18h)", v.GetPromptText(), "72 ticks at 4/h, 24h/day -> (18h)");
            v.Interact();
            Check.True(v.LastResult.success, "placed with 4 ticks/hour");
            Check.Equal(gm.State.tickIndex + 72, gm.State.FindCity("ashford").wiretapUntilTick, "72-tick window at 4/h");
            Check.Equal("Wiretap active — 18h left", v.GetPromptText(), "remaining 72 ticks at 4/h -> 18h left");
            cfg = NewConfig();
            cfg.wiretapDurationTicks = 48;
            gm = NewGame(cfg);
            Check.Equal("Place wiretap — $150 clean (2 d)", v.GetPromptText(), "48 ticks -> (2 d)");
        }

        // =================================================================== optional copy-table prompts

        private static void Prompts_CopyTableOverrides_AllFive()
        {
            GameManager gm = NewGame();
            Own(gm, "ashford_grow");

            // LabBench: world-labels-spec §7 wording via templates; tokens {cost} / {level}
            LabBenchInteractable lab = new LabBenchInteractable();
            SetField(lab, "siteId", "ashford_grow");
            SetField(lab, "promptUpgrade", "Upgrade the lab");
            Check.Equal("Upgrade the lab", lab.GetPromptText(), "lab: template without tokens");
            SetField(lab, "promptUpgrade", "Upgrade the lab — {cost}");
            Check.Equal("Upgrade the lab — $150", lab.GetPromptText(), "lab: {cost} token");
            SetField(lab, "promptNotOwned", "Private bench");
            LabBenchInteractable unowned = new LabBenchInteractable();
            SetField(unowned, "siteId", "ashford_spur");
            SetField(unowned, "promptNotOwned", "Private bench");
            Check.Equal("Private bench", unowned.GetPromptText(), "lab: not-owned override");
            SetField(unowned, "promptNotLab", "No lab here");
            Own(gm, "ashford_spur");
            Check.Equal("No lab here", unowned.GetPromptText(), "lab: not-lab override");
            SetField(lab, "promptMaxed", "Lab at max level — Level {level}");
            gm.State.FindBusiness("ashford_grow", out _).labLevel = 3;
            Check.Equal("Lab at max level — Level 3", lab.GetPromptText(), "lab: {level} token in maxed prompt");

            // CivicDesk: "Court the {name}" / "{name} in your pocket — {favor}"
            CivicDeskInteractable desk = new CivicDeskInteractable();
            SetField(desk, "promptBribe", "Court the {name}");
            Check.Equal("Court the Sheriff", desk.GetPromptText(), "civic: bribe override {name}");
            SetField(desk, "promptInPocket", "{name} in your pocket — {favor}");
            Pillar(gm, "ashford", "sheriff").favor = 64;
            Check.Equal("Sheriff in your pocket — 64", desk.GetPromptText(), "civic: in-pocket override {name}/{favor}");
            SetField(desk, "pillarId", "union_boss");
            SetField(desk, "pillarDisplayName", "Union Boss");
            Pillar(gm, "ashford", "union_boss").favor = 50;
            Check.Equal("Union Boss in your pocket — 50", desk.GetPromptText(), "civic: union boss in pocket");

            // ConvoyBoard: dispatch + no-route templates
            CityState ashford = gm.State.FindCity("ashford");
            BottleStocks.Add(ashford.crate, "herb", 100, 6);
            ConvoyBoardInteractable board = new ConvoyBoardInteractable();
            SetField(board, "promptDispatch", "Ship {units} {product} to {city} ({eta})");
            Check.Equal("Ship 4 Herb to Red Mesa (2h)", board.GetPromptText(), "convoy: dispatch override tokens");
            SetField(board, "promptNoRoute", "No way to {city}");
            SetField(board, "toCityId", "farcity");
            Check.Equal("No way to Far City", board.GetPromptText(), "convoy: no-route override {city}");

            // MarketBoard: plain prompt override
            MarketBoardInteractable market = new MarketBoardInteractable();
            SetField(market, "prompt", "Read the market board");
            Check.Equal("Read the market board", market.GetPromptText(), "market: prompt override");
            SetField(market, "prompt", "");
            Check.Equal("Check market demand", market.GetPromptText(), "market: empty override -> built-in");

            // Wiretap: place + active templates
            WiretapInteractable wiretap = new WiretapInteractable();
            SetField(wiretap, "promptPlace", "Plant a wiretap — {cost} ({duration})");
            Check.Equal("Plant a wiretap — $150 (3 d)", wiretap.GetPromptText(), "wiretap: place override tokens");
            SetField(wiretap, "promptActive", "Wiretap — {hours}h");
            gm.State.FindCity("ashford").wiretapUntilTick = gm.State.tickIndex + 72;
            Check.Equal("Wiretap — 72h", wiretap.GetPromptText(), "wiretap: active override {hours}");
            gm.State.tickIndex += 10;
            Check.Equal("Wiretap — 62h", wiretap.GetPromptText(), "wiretap: active override updates with hours left");
        }

        // =================================================================== contract + static

        private static void Contract_Attributes_SerializedFields_Defaults()
        {
            Type[] types =
            {
                typeof(LabBenchInteractable), typeof(CivicDeskInteractable), typeof(ConvoyBoardInteractable),
                typeof(MarketBoardInteractable), typeof(WiretapInteractable)
            };
            for (int i = 0; i < types.Length; i++)
            {
                Type t = types[i];
                Check.True(t.IsPublic && t.IsSealed, t.Name + " is a public sealed MonoBehaviour");
                Check.True(typeof(MonoBehaviour).IsAssignableFrom(t), t.Name + " : MonoBehaviour");
                Check.True(typeof(IInteractable).IsAssignableFrom(t), t.Name + " implements IInteractable (PlayerInteractor calls GetPromptText/Interact)");
                Check.NotNull(t.GetMethod("GetPromptText", BindingFlags.Instance | BindingFlags.Public), t.Name + ".GetPromptText()");
                Check.NotNull(t.GetMethod("Interact", BindingFlags.Instance | BindingFlags.Public), t.Name + ".Interact()");
                Check.NotNull(t.GetCustomAttribute<DisallowMultipleComponent>(), t.Name + " [DisallowMultipleComponent]");

                object[] requires = t.GetCustomAttributes(typeof(RequireComponent), false);
                bool hasBox = false;
                for (int r = 0; r < requires.Length; r++)
                {
                    RequireComponent rc = (RequireComponent)requires[r];
                    if (rc.Required == typeof(BoxCollider)) hasBox = true;
                }
                Check.True(hasBox, t.Name + " [RequireComponent(typeof(BoxCollider))]");
            }

            // serialized fields (name, default) per component - the fields Mika's wiring binds by name
            AssertSerialized(typeof(LabBenchInteractable), "siteId", "");
            AssertSerialized(typeof(LabBenchInteractable), "promptUpgrade", "");
            AssertSerialized(typeof(LabBenchInteractable), "promptMaxed", "");
            AssertSerialized(typeof(LabBenchInteractable), "promptNotOwned", "");
            AssertSerialized(typeof(LabBenchInteractable), "promptNotLab", "");
            AssertSerialized(typeof(CivicDeskInteractable), "cityId", "");
            AssertSerialized(typeof(CivicDeskInteractable), "pillarId", "sheriff");
            AssertSerialized(typeof(CivicDeskInteractable), "pillarDisplayName", "");
            AssertSerialized(typeof(CivicDeskInteractable), "promptBribe", "");
            AssertSerialized(typeof(CivicDeskInteractable), "promptInPocket", "");
            AssertSerialized(typeof(ConvoyBoardInteractable), "fromCityId", "");
            AssertSerialized(typeof(ConvoyBoardInteractable), "toCityId", "");
            AssertSerialized(typeof(ConvoyBoardInteractable), "productId", "");
            AssertSerialized(typeof(ConvoyBoardInteractable), "units", 4);
            AssertSerialized(typeof(ConvoyBoardInteractable), "promptDispatch", "");
            AssertSerialized(typeof(ConvoyBoardInteractable), "promptNoRoute", "");
            AssertSerialized(typeof(MarketBoardInteractable), "cityId", "");
            AssertSerialized(typeof(MarketBoardInteractable), "prompt", "");
            AssertSerialized(typeof(WiretapInteractable), "cityId", "");
            AssertSerialized(typeof(WiretapInteractable), "promptPlace", "");
            AssertSerialized(typeof(WiretapInteractable), "promptActive", "");

            // error-field defaults
            Check.Equal("", new LabBenchInteractable().LastError, "LabBench LastError default");
            Check.Equal("", new CivicDeskInteractable().LastError, "CivicDesk LastError default");
            Check.Equal("", new ConvoyBoardInteractable().LastError, "ConvoyBoard LastError default");
            Check.Equal("", new MarketBoardInteractable().LastError, "MarketBoard LastError default");
            Check.Equal("", new WiretapInteractable().LastError, "Wiretap LastError default");
            Check.False(new LabBenchInteractable().LastResult.success, "LabBench LastResult default is not success");
            Check.False(new CivicDeskInteractable().LastResult.success, "CivicDesk LastResult default is not success");
            Check.False(new ConvoyBoardInteractable().LastResult.success, "ConvoyBoard LastResult default is not success");
            Check.False(new WiretapInteractable().LastResult.success, "Wiretap LastResult default is not success");
        }

        private static void AssertSerialized(Type t, string fieldName, object expectedDefault)
        {
            FieldInfo f = t.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Check.NotNull(f, t.Name + "." + fieldName + " exists");
            Check.NotNull(f.GetCustomAttribute<SerializeField>(), t.Name + "." + fieldName + " is [SerializeField]");
            object instance = Activator.CreateInstance(t);
            Check.Equal(expectedDefault, f.GetValue(instance), t.Name + "." + fieldName + " default");
        }

        private static void Static_Leap2Sources_NoStateMutation_NoHardcodedCosts_CoreCalls()
        {
            string[] files =
            {
                "Leap2PromptFormat.cs", "LabBenchInteractable.cs", "CivicDeskInteractable.cs",
                "ConvoyBoardInteractable.cs", "MarketBoardInteractable.cs", "WiretapInteractable.cs"
            };
            string[] forbiddenMutation =
            {
                "dirtyCash", "cleanCash", "AddDirtyCash", "AddCleanCash", "TrySpend", "AddBottle", "AddIngredient",
                "AddProductUnits", "TryTakeBottle", "TrySpend", ".labLevel =", ".labLevel+", ".favor =", ".favor+",
                ".receipts =", ".wiretapUntilTick =", ".convoys.Add", ".crate.Add", ".marketDemand.Add",
                ".owner =", "UnityEngine.Random", "System.Random", "DateTime", "Guid", "GameEvents."
            };
            string[] code = new string[files.Length];
            for (int i = 0; i < files.Length; i++)
            {
                string raw = ReadLeap2(files[i]);
                code[i] = CodeOnly(raw);
                for (int k = 0; k < forbiddenMutation.Length; k++)
                {
                    Check.False(code[i].Contains(forbiddenMutation[k]), files[i] + " code must not contain '" + forbiddenMutation[k] + "'");
                }
                // no hardcoded city / product / site ids in code (the format helper alone owns the
                // PillarIds -> display-name table in PillarName)
                Check.False(code[i].Contains("ashford") || code[i].Contains("redmesa") || code[i].Contains("city_b"), files[i] + " code has no hardcoded city id");
                Check.False(code[i].Contains("\"herb\"") || code[i].Contains("\"bourbon\""), files[i] + " code has no hardcoded product id literal");
                if (i != 0)
                {
                    // CivicDeskInteractable's serialized default pillarId is "sheriff" (one occurrence,
                    // the Inspector default); no other pillar id literal may appear anywhere in the 5 interactables.
                    string pillarCode = i == 2 ? code[i].Replace("private string pillarId = \"sheriff\";", "") : code[i];
                    Check.False(pillarCode.Contains("\"sheriff\"") || pillarCode.Contains("\"judge\"") || pillarCode.Contains("\"mayor\"") || pillarCode.Contains("\"union_boss\""), files[i] + " code has no pillar id literal beyond CivicDesk's serialized default");
                }
            }

            // prompt format is the one home for arrows / em dash
            string format = code[0];
            Check.True(format.Contains("▲") && format.Contains("▼") && format.Contains("—"), "format holds arrows + em dash");
            for (int i = 1; i < files.Length; i++)
            {
                Check.False(code[i].Contains("▲") || code[i].Contains("▼"), files[i] + " builds no arrow literal itself (Leap2PromptFormat owns them)");
            }

            // each mutating interactable calls exactly its Core method; MarketBoard calls none
            Check.Equal(1, CountOf(code[1], "TryUpgradeLab("), "LabBench calls TryUpgradeLab once");
            Check.Equal(1, CountOf(code[2], "TryBribePillar("), "CivicDesk calls TryBribePillar once");
            Check.Equal(1, CountOf(code[3], "TryDispatchConvoy("), "ConvoyBoard calls TryDispatchConvoy once");
            Check.Equal(1, CountOf(code[5], "TryPlaceWiretap("), "Wiretap calls TryPlaceWiretap once");
            string market = code[4];
            Check.False(market.Contains("TryUpgradeLab(") || market.Contains("TryBribePillar(") || market.Contains("TryDispatchConvoy(") || market.Contains("TryPlaceWiretap("), "MarketBoard calls no mutating Core action");
            Check.True(market.Contains("MarketRules.ModifierFor("), "MarketBoard reads MarketRules.ModifierFor");
            Check.True(code[3].Contains("ConvoyRules.TravelTicks(") && code[3].Contains("ConvoyRules.UnitsOf("), "ConvoyBoard reads ConvoyRules.TravelTicks/UnitsOf");
            Check.True(code[5].Contains("WiretapRules.IsActive(") && code[5].Contains("WiretapRules.TicksRemaining("), "Wiretap reads WiretapRules.IsActive/TicksRemaining");
            Check.True(code[1].Contains("LabRules.UpgradeCost(") && code[1].Contains("LabRules.MaxLevel(") && code[1].Contains("LabRules.IsLabCapable("), "LabBench reads LabRules cost/max/capable");
            Check.True(code[2].Contains("CivicRules.FindPillar("), "CivicDesk reads CivicRules.FindPillar");

            // all five keep the minigame guard in GetPromptText + Interact (same pattern as PropertySignInteractable)
            for (int i = 1; i < files.Length; i++)
            {
                Check.True(CountOf(code[i], "MinigameDirector.IsActive") >= 2, files[i] + " guards prompt + Interact with MinigameDirector.IsActive");
                Check.True(code[i].Contains("GameManager.Instance"), files[i] + " resolves GameManager.Instance");
                Check.True(code[i].Contains("IInteractable"), files[i] + " implements IInteractable");
            }
        }

        private static int CountOf(string haystack, string needle)
        {
            int count = 0;
            int index = 0;
            while ((index = haystack.IndexOf(needle, index, StringComparison.Ordinal)) >= 0)
            {
                count++;
                index += needle.Length;
            }
            return count;
        }
    }
}
