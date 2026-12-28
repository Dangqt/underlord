using System;
using System.Collections.Generic;
using Underlord.Core;
using Underlord.Gameplay;
using UnityEngine;

namespace Underlord.HandsVerifier
{
    public static partial class Tests
    {
        // =================================================================== ShopCounterInteractable: hours gate

        private static void ShopCounter_ClosedOutsideDay_PromptAndRefusal()
        {
            GameManager gm = NewGame();                     // tick 7 = Day 1 07:00 (Morning: shops shut)
            ShopCounterInteractable shop = Attach<ShopCounterInteractable>("HardwareCounter");
            Check.Equal("Shop closed \u2014 opens 08:00", shop.GetPromptText(), "07:00 Morning: closed prompt");
            Check.Equal("Herb \u2014 $20", shop.NextOfferLabel, "NextOfferLabel still resolves the offer while shut");
            Check.Equal("herb", shop.NextOfferId, "NextOfferId still resolves while shut");

            shop.Interact();
            Check.Equal("Shops are shut \u2014 open 08:00 to 18:00.", shop.LastError, "refusal copy (§5 #4)");
            Check.Equal(0, shop.PurchasesCompleted, "nothing bought when shut");
            Check.Equal(0, shop.LastPricePaid, "LastPricePaid 0");
            Check.Equal(500, gm.State.player.dirtyCash, "dirty cash untouched");
            Check.Equal(200, gm.State.player.cleanCash, "clean cash untouched");
            Check.Equal("Herb \u2014 $20", shop.NextOfferLabel, "rotation cursor untouched by the refusal");

            long[] shutTicks = { 7, 18, 21, 28, 30 };       // 07:00 Morning, 18:00 Dusk, 21:00 Curfew, 04:00 Locked, 06:00 Locked
            for (int i = 0; i < shutTicks.Length; i++)
            {
                AtTick(gm, shutTicks[i]);
                Check.Equal("Shop closed \u2014 opens 08:00", shop.GetPromptText(), "closed prompt at tick " + shutTicks[i]);
                shop.Interact();
                Check.Equal("Shops are shut \u2014 open 08:00 to 18:00.", shop.LastError, "refusal at tick " + shutTicks[i]);
                Check.Equal(0, shop.PurchasesCompleted, "still nothing bought at tick " + shutTicks[i]);
            }

            // hours come from BalanceConfig (no hardcoded 08:00 / 18:00)
            BalanceConfig cfg = NewConfig();
            cfg.shopsOpenHour = 9;
            cfg.shopsCloseHour = 20;
            gm = NewGame(cfg);
            shop = Attach<ShopCounterInteractable>("HardwareCounter2");
            AtTick(gm, 8);                                  // 08:00: still Morning with shopsOpenHour 9
            Check.Equal("Shop closed \u2014 opens 09:00", shop.GetPromptText(), "custom open hour prompt");
            shop.Interact();
            Check.Equal("Shops are shut \u2014 open 09:00 to 20:00.", shop.LastError, "custom hours refusal");
            AtTick(gm, 9);                                  // 09:00 Day
            Check.Equal("Buy Herb \u2014 $20", shop.GetPromptText(), "open at the configured hour");
            AtTick(gm, 19);                                 // still Day (close 20)
            Check.Equal("Buy Herb \u2014 $20", shop.GetPromptText(), "still open before the configured close hour");
            AtTick(gm, 20);                                 // closed
            Check.Equal("Shop closed \u2014 opens 09:00", shop.GetPromptText(), "closed at the configured close hour");
        }

        private static void ShopCounter_OpenInDay_SellsAsBefore()
        {
            GameManager gm = NewGame();
            AtTick(gm, 8);                                  // 08:00 Day
            Check.True(gm.IsShopOpenNow, "08:00: IsShopOpenNow true");
            ShopCounterInteractable shop = Attach<ShopCounterInteractable>("HardwareCounter");
            Check.Equal("Buy Herb \u2014 $20", shop.GetPromptText(), "open prompt (base offer = first product)");

            shop.Interact();
            Check.Equal("", shop.LastError, "first purchase ok");
            Check.Equal(1, shop.PurchasesCompleted, "purchase 1");
            Check.Equal(20, shop.LastPricePaid, "paid $20");
            Check.Equal(480, gm.State.player.dirtyCash, "dirty-first TrySpend: 500 -> 480");
            Check.Equal(200, gm.State.player.cleanCash, "clean cash untouched");
            Check.Equal("Buy Chili \u2014 $5", shop.GetPromptText(), "rotation advanced to the first ingredient");

            shop.Interact();
            Check.Equal(2, shop.PurchasesCompleted, "purchase 2");
            Check.Equal(5, shop.LastPricePaid, "ingredient cost 5");
            Check.Equal(475, gm.State.player.dirtyCash, "475");
            Check.Equal(1, gm.GetIngredientCount("chili"), "chili in stock");
            Check.Equal("Buy Mint \u2014 $4", shop.GetPromptText(), "rotation advanced to the second ingredient");

            shop.Interact();
            Check.Equal(3, shop.PurchasesCompleted, "purchase 3");
            Check.Equal(471, gm.State.player.dirtyCash, "471");
            Check.Equal(1, gm.GetIngredientCount("mint"), "mint in stock");
            Check.Equal("Buy Herb \u2014 $20", shop.GetPromptText(), "rotation wrapped back to the base bottle");

            AtTick(gm, 17);                                 // 17:00 still Day
            Check.Equal("Buy Herb \u2014 $20", shop.GetPromptText(), "still open at 17:00");
            AtTick(gm, 18);                                 // 18:00 Dusk: shut
            Check.Equal("Shop closed \u2014 opens 08:00", shop.GetPromptText(), "shut at 18:00");
            shop.Interact();
            Check.Equal("Shops are shut \u2014 open 08:00 to 18:00.", shop.LastError, "refused at 18:00");
            Check.Equal(3, shop.PurchasesCompleted, "no purchase at 18:00");
            Check.Equal(471, gm.State.player.dirtyCash, "cash untouched at 18:00");

            AtTick(gm, 32);                                 // next day 08:00: open again, rotation kept
            Check.Equal("Buy Herb \u2014 $20", shop.GetPromptText(), "open again next morning, same offer");
            shop.Interact();
            Check.Equal(4, shop.PurchasesCompleted, "purchase after reopening");
            Check.Equal(451, gm.State.player.dirtyCash, "451");
        }

        private static void ShopCounter_NoGame_PromptEmpty_InteractNoGame()
        {
            SetInstance(null);
            ShopCounterInteractable shop = Attach<ShopCounterInteractable>("HardwareCounter");
            Check.Equal("", shop.GetPromptText(), "no game: empty prompt");
            shop.Interact();
            Check.Equal("no active game", shop.LastError, "no game: Interact reports no active game");
            Check.Equal(0, shop.PurchasesCompleted, "nothing bought");
        }

        // =================================================================== TrashCollectorInteractable (real Core)

        private static void TrashCollector_SiteFlow_PromptStatus_PayReset_Event()
        {
            GameManager gm = NewGame();
            Own(gm, "ashford_grow");
            BusinessState grow = gm.State.FindBusiness("ashford_grow", out _);
            WasteRules.AddWaste(grow, 6, gm.Config);         // waste 6, care 88
            Check.Equal(6, grow.waste, "fixture: 6 bags of waste");
            Check.Equal(WasteRules.CareFor(6, gm.Config), grow.care, "fixture: care follows WasteRules.CareFor");

            TrashCollectorInteractable trash = Attach<TrashCollectorInteractable>("Hands_TrashCollector");
            SetField(trash, "siteId", "ashford_grow");
            List<string> collected = new List<string>();
            trash.Collected += delegate(int cash, int waste) { collected.Add(cash + ":" + waste); };

            Check.Equal("Trash Collector", trash.Title, "default title");
            Check.Equal("ashford_grow", trash.SiteId, "SiteId");
            Check.Equal(6, trash.WasteBags, "WasteBags preview 6");
            Check.Equal(24, trash.PreviewPayout, "PreviewPayout 6 * $4");
            Check.Equal("Trash Collector \u2014 6 bags \u00B7 $24", trash.StatusLine, "StatusLine preview");
            Check.Equal("Recycle the trash", trash.GetPromptText(), "collect prompt");
            Check.Equal("", trash.LastError, "LastError clean before first Interact");
            Check.False(trash.LastResult.success, "LastResult default before first Interact");

            int dirtyBefore = gm.State.player.dirtyCash;
            trash.Interact();
            Check.True(trash.LastResult.success, "collection ok");
            Check.Equal("", trash.LastError, "no LastError after collection");
            Check.Equal(24, trash.LastCash, "LastCash 24");
            Check.Equal(6, trash.LastWaste, "LastWaste 6");
            Check.Seq(new[] { "24:6" }, collected, "Collected(24, 6) raised once");
            Check.Equal(dirtyBefore + 24, gm.State.player.dirtyCash, "dirty cash +24");
            Check.Equal(0, grow.waste, "waste reset to 0 by Core");
            Check.Equal(gm.Config.careMax, grow.care, "care reset to careMax by Core");
            WorldEvent lastLog = gm.State.log[gm.State.log.Count - 1];
            Check.Equal(WorldEventTypes.TrashCollected, lastLog.type, "Core logged trash_collected");
            Check.Equal("Collected 6 bags of trash in Ashford ($24 dirty).", lastLog.summary, "Core's trash_collected summary");
            Check.Equal("ashford_grow", lastLog.targetId, "event target = site");

            // empty yard after the collection
            Check.Equal(0, trash.WasteBags, "WasteBags 0 after collection");
            Check.Equal(0, trash.PreviewPayout, "PreviewPayout 0 after collection");
            Check.Equal("Trash Collector \u2014 yard clean", trash.StatusLine, "StatusLine yard clean");
            Check.Equal("Nothing to collect \u2014 yard clean.", trash.GetPromptText(), "empty prompt");
            trash.Interact();
            Check.False(trash.LastResult.success, "empty-yard Interact reports failure");
            Check.Equal("Nothing to collect \u2014 yard clean.", trash.LastError, "empty-yard LastError");
            Check.Equal(0, trash.LastCash, "LastCash 0");
            Check.Equal(0, trash.LastWaste, "LastWaste 0");
            Check.Seq(new[] { "24:6" }, collected, "no Collected event on an empty yard");

            // singular bag + custom title + prompt override
            WasteRules.AddWaste(grow, 1, gm.Config);
            TrashCollectorInteractable custom = Attach<TrashCollectorInteractable>("TrashCustom");
            SetField(custom, "siteId", "ashford_grow");
            SetField(custom, "title", "Yard Bags");
            SetField(custom, "promptOverride", "Haul the bags");
            Check.Equal("Yard Bags", custom.Title, "custom title");
            Check.Equal("Yard Bags \u2014 1 bag \u00B7 $4", custom.StatusLine, "singular bag status line");
            Check.Equal("Haul the bags", custom.GetPromptText(), "prompt override");
            custom.Interact();
            Check.Equal(4, custom.LastCash, "1 bag pays $4");
            Check.Equal(1, custom.LastWaste, "LastWaste 1");
            Check.Equal(dirtyBefore + 28, gm.State.player.dirtyCash, "dirty cash +$4 more");

            // a site the player does not own is never previewed or collected
            BusinessState spur = gm.State.FindBusiness("ashford_spur", out _);
            WasteRules.AddWaste(spur, 3, gm.Config);
            TrashCollectorInteractable unowned = Attach<TrashCollectorInteractable>("TrashUnowned");
            SetField(unowned, "siteId", "ashford_spur");
            Check.Equal(0, unowned.WasteBags, "unowned site not previewed");
            Check.Equal("Nothing to collect \u2014 yard clean.", unowned.GetPromptText(), "unowned site prompt");
            unowned.Interact();
            Check.Equal("Nothing to collect \u2014 yard clean.", unowned.LastError, "unowned site refused");
            Check.Equal(3, spur.waste, "unowned site waste untouched");
            Check.Equal(0, Debug.Warnings.Count + Debug.Errors.Count, "no warnings/errors");
        }

        private static void TrashCollector_CityWide_MultipleSites_OwnedOnly()
        {
            GameManager gm = NewGame();
            Own(gm, "ashford_grow");
            Own(gm, "ashford_spur");
            BusinessState grow = gm.State.FindBusiness("ashford_grow", out _);
            BusinessState spur = gm.State.FindBusiness("ashford_spur", out _);
            WasteRules.AddWaste(grow, 3, gm.Config);
            WasteRules.AddWaste(spur, 2, gm.Config);

            TrashCollectorInteractable city = Attach<TrashCollectorInteractable>("Hands_TrashCollector");
            // siteId "" + cityId "" = city-wide in the player's current city
            List<string> collected = new List<string>();
            city.Collected += delegate(int cash, int waste) { collected.Add(cash + ":" + waste); };
            Check.Equal(5, city.WasteBags, "city-wide WasteBags 3 + 2");
            Check.Equal(20, city.PreviewPayout, "city-wide PreviewPayout 5 * $4");
            Check.Equal("Trash Collector \u2014 5 bags \u00B7 $20", city.StatusLine, "city-wide status line");
            Check.Equal("Recycle the trash", city.GetPromptText(), "city-wide prompt");

            int logBefore = gm.State.log.Count;
            city.Interact();
            Check.True(city.LastResult.success, "city-wide collection ok");
            Check.Equal(20, city.LastCash, "paid 20");
            Check.Equal(5, city.LastWaste, "5 bags taken");
            Check.Seq(new[] { "20:5" }, collected, "one Collected(20, 5) for the city-wide press");
            Check.Equal(0, grow.waste, "grow waste 0");
            Check.Equal(0, spur.waste, "spur waste 0");
            Check.Equal(520, gm.State.player.dirtyCash, "dirty 500 -> 520");
            int trashEvents = 0;
            for (int i = logBefore; i < gm.State.log.Count; i++)
            {
                if (gm.State.log[i] != null && gm.State.log[i].type == WorldEventTypes.TrashCollected) trashEvents++;
            }
            Check.Equal(2, trashEvents, "Core logs one trash_collected per site");
            Check.Equal(0, city.WasteBags, "no bags left");
            city.Interact();
            Check.False(city.LastResult.success, "second city-wide press: nothing to collect");
            Check.Seq(new[] { "20:5" }, collected, "no new Collected event");

            // an unowned site's waste is ignored even when it sits in the same city
            Own(gm, "ashford_grow");
            gm.State.FindBusiness("ashford_spur", out _).owner = OwnerIds.Neutral;
            WasteRules.AddWaste(grow, 1, gm.Config);
            WasteRules.AddWaste(spur, 4, gm.Config);
            Check.Equal(1, city.WasteBags, "only the player-owned site counts");
            Check.Equal(4, city.PreviewPayout, "payout for the owned site only");
            city.Interact();
            Check.Equal(4, city.LastCash, "collected $4");
            Check.Equal(1, city.LastWaste, "1 bag");
            Check.Equal(4, spur.waste, "neutral site's waste untouched");
            Check.Equal(WasteRules.CareFor(4, gm.Config), spur.care, "neutral site's care untouched (WasteRules.CareFor(4) = 92)");
        }

        private static void TrashCollector_EdgeCases_Empty_NoGame_DirtyCap_Minigame()
        {
            // no game
            TrashCollectorInteractable trash = Attach<TrashCollectorInteractable>("Trash");
            SetField(trash, "siteId", "ashford_grow");
            SetInstance(null);
            Check.Equal("", trash.GetPromptText(), "no game -> empty prompt");
            Check.Equal(0, trash.WasteBags, "no game -> WasteBags 0");
            Check.Equal(0, trash.PreviewPayout, "no game -> PreviewPayout 0");
            Check.Equal("Trash Collector \u2014 yard clean", trash.StatusLine, "no game -> yard clean status");
            trash.Interact();
            Check.Equal("no active game", trash.LastError, "no game LastError");
            Check.False(trash.LastResult.success, "no game: LastResult fail");

            // dirty cap: Core still clears the waste, pays $0
            GameManager gm = NewGame();
            Own(gm, "ashford_grow");
            BusinessState grow = gm.State.FindBusiness("ashford_grow", out _);
            WasteRules.AddWaste(grow, 6, gm.Config);
            gm.State.player.dirtyCash = gm.Config.dirtyCap; // 5000 = cap, no laundering front
            trash = Attach<TrashCollectorInteractable>("TrashCapped");
            SetField(trash, "siteId", "ashford_grow");
            List<string> collected = new List<string>();
            trash.Collected += delegate(int cash, int waste) { collected.Add(cash + ":" + waste); };
            Check.Equal(24, trash.PreviewPayout, "preview is nominal ($24) before Core applies the dirty cap");
            trash.Interact();
            Check.True(trash.LastResult.success, "collection ok even when the cap swallows the cash");
            Check.Equal("", trash.LastError, "no LastError at the cap");
            Check.Equal(0, trash.LastCash, "LastCash 0 (dirty cap)");
            Check.Equal(6, trash.LastWaste, "6 bags taken");
            Check.Seq(new[] { "0:6" }, collected, "Collected(0, 6) at the dirty cap");
            Check.Equal(0, grow.waste, "waste cleared by Core");
            Check.Equal(gm.Config.careMax, grow.care, "care reset by Core");
            Check.Equal(gm.Config.dirtyCap, gm.State.player.dirtyCash, "dirty cash stays at the cap");
            WorldEvent capLog = gm.State.log[gm.State.log.Count - 1];
            Check.Equal(WorldEventTypes.TrashCollected, capLog.type, "trash_collected still logged");
            Check.True(capLog.summary.EndsWith("($0 dirty).", StringComparison.Ordinal), "Core's summary shows $0: " + capLog.summary);

            // minigame guard
            gm = NewGame();
            Own(gm, "ashford_grow");
            grow = gm.State.FindBusiness("ashford_grow", out _);
            WasteRules.AddWaste(grow, 2, gm.Config);
            trash = Attach<TrashCollectorInteractable>("TrashGame");
            SetField(trash, "siteId", "ashford_grow");
            Check.True(MinigameDirector.TryBegin("still_pressure"), "real MinigameDirector starts still_pressure");
            Check.Equal("", trash.GetPromptText(), "minigame hides the prompt");
            trash.Interact();
            Check.Equal(2, grow.waste, "minigame: Interact is a no-op");
            Check.Equal(500, gm.State.player.dirtyCash, "minigame: no payout");
            MinigameDirector.Cancel();
            Check.False(MinigameDirector.IsActive, "real MinigameDirector idle after Cancel");
            Check.Equal("Recycle the trash", trash.GetPromptText(), "prompt returns after the minigame");

            // unknown site id
            TrashCollectorInteractable ghost = Attach<TrashCollectorInteractable>("TrashGhost");
            SetField(ghost, "siteId", "ghost");
            Check.Equal(0, ghost.WasteBags, "unknown site -> 0 bags");
            Check.Equal("Nothing to collect \u2014 yard clean.", ghost.GetPromptText(), "unknown site prompt");
            ghost.Interact();
            Check.Equal("Nothing to collect \u2014 yard clean.", ghost.LastError, "unknown site Interact fails");
            Check.False(ghost.LastResult.success, "unknown site LastResult fail");

            // trashCashPerBag 0: pays 0, clears waste
            BalanceConfig cfg = NewConfig();
            cfg.trashCashPerBag = 0;
            gm = NewGame(cfg);
            Own(gm, "ashford_grow");
            grow = gm.State.FindBusiness("ashford_grow", out _);
            WasteRules.AddWaste(grow, 3, gm.Config);
            trash = Attach<TrashCollectorInteractable>("TrashFree");
            SetField(trash, "siteId", "ashford_grow");
            Check.Equal(0, trash.PreviewPayout, "per-bag 0 -> preview payout 0");
            trash.Interact();
            Check.Equal(0, trash.LastCash, "paid 0");
            Check.Equal(3, trash.LastWaste, "3 bags taken");
            Check.Equal(0, grow.waste, "waste cleared");
            Check.True(trash.LastResult.success, "still a successful collection");
        }

        // =================================================================== StashContainerInteractable (real Core)

        private static StashContainerInteractable NewStash(string name, string kind)
        {
            StashContainerInteractable stash = Attach<StashContainerInteractable>(name);
            if (kind != null) SetField(stash, "kind", kind);
            return stash;
        }

        private static void Stash_CreateOnFirstInteract_DepositUpToFreeCapacity()
        {
            GameManager gm = NewGame();
            CityState ash = gm.State.FindCity("ashford");
            StashContainerInteractable stash = NewStash("Hands_StashLocker", null);
            List<string> created = new List<string>();
            List<string> deposited = new List<string>();
            List<string> withdrawn = new List<string>();
            stash.Created += delegate(string id) { created.Add(id); };
            stash.Deposited += delegate(string p, int n) { deposited.Add(p + ":" + n); };
            stash.Withdrawn += delegate(string p, int n) { withdrawn.Add(p + ":" + n); };

            Check.Equal("", stash.StashId, "no stash id before the first Interact");
            Check.Equal("locker", stash.Kind, "default kind locker");
            Check.True(stash.Stash == null, "no stash yet");
            Check.Equal("Open the stash locker", stash.GetPromptText(), "first prompt: Open the stash locker");

            // first Interact (empty crate): creates stash_1 (locker, capacity 24), then finds nothing to deposit
            stash.Interact();
            Check.Equal("stash_1", stash.StashId, "stash created and remembered");
            Check.Seq(new[] { "stash_1" }, created, "Created(stash_1) raised");
            Check.True(stash.Stash != null, "Stash resolved");
            Check.Equal("locker", stash.Stash.kind, "stash kind locker");
            Check.Equal(StashKinds.CapacityFor("locker", gm.Config), stash.Stash.capacity, "capacity from BalanceConfig.stashCapacityLocker");
            Check.Equal(24, stash.Stash.capacity, "locker capacity 24");
            Check.Equal(0, stash.Stash.count, "stash empty");
            Check.False(stash.LastResult.success, "empty crate: deposit did not happen");
            Check.Equal("Nothing in the crate to stash.", stash.LastError, "nothing to deposit copy");
            Check.Equal(0, stash.LastDeposited, "LastDeposited 0");
            Check.Equal(0, deposited.Count, "no Deposited event");
            Check.Equal("Stash Locker \u2014 0/24", stash.GetPromptText(), "prompt shows counts once the stash exists");

            // deposit: 30 herb in the crate -> 24 move into the stash (up to free capacity), 6 stay
            BottleStocks.Add(ash.crate, "herb", 100, 30);
            stash.Interact();
            Check.True(stash.LastResult.success, "deposit ok");
            Check.Equal("", stash.LastError, "no LastError after deposit");
            Check.Equal(24, stash.LastDeposited, "LastDeposited 24 (free capacity)");
            Check.Seq(new[] { "herb:24" }, deposited, "Deposited(herb, 24)");
            Check.Equal("herb", stash.Stash.productId, "stash product herb");
            Check.Equal(24, stash.Stash.count, "stash count 24");
            Check.Equal(6, StashRules.UnitsOf(ash.crate, "herb"), "6 herb left in the crate");
            Check.Equal(1, gm.Stashes.Count, "one stash in the state");
            Check.Equal("Stash Locker \u2014 24/24", stash.GetPromptText(), "prompt 24/24");
            Check.Seq(new[] { "stash_1" }, created, "no second creation");
            Check.Equal("stash_1", gm.Stashes[0].id, "Core stash id");

            // full: refused with the §5 #6 copy, nothing moves
            stash.Interact();
            Check.False(stash.LastResult.success, "full stash refuses");
            Check.Equal("Stash full \u2014 sell, move, or upgrade.", stash.LastError, "stash full copy");
            Check.Equal(0, stash.LastDeposited, "LastDeposited reset to 0");
            Check.Equal(24, stash.Stash.count, "count unchanged");
            Check.Equal(6, StashRules.UnitsOf(ash.crate, "herb"), "crate unchanged");
            Check.Seq(new[] { "herb:24" }, deposited, "no new Deposited event");
        }

        private static void Stash_Withdraw_Public_ProductLock_Capacity_Conservation()
        {
            GameManager gm = NewGame();
            CityState ash = gm.State.FindCity("ashford");
            BottleStocks.Add(ash.crate, "herb", 100, 30);
            BottleStocks.Add(ash.crate, "bourbon", 100, 5);
            StashContainerInteractable stash = NewStash("Hands_StashLocker", "locker");
            List<string> withdrawn = new List<string>();
            stash.Withdrawn += delegate(string p, int n) { withdrawn.Add(p + ":" + n); };

            stash.Interact();                               // creates stash_1, deposits 24 herb (first catalog product with crate units)
            Check.Equal("stash_1", stash.StashId, "created");
            Check.Equal(24, stash.Stash.count, "24 herb deposited");
            Check.Equal(6, StashRules.UnitsOf(ash.crate, "herb"), "6 herb left in crate");

            // Withdraw 10 herb -> stash 14, crate herb 16 (plain bottles back in the crate)
            CoreResult w = stash.Withdraw("herb", 10);
            Check.True(w.success, "withdraw ok");
            Check.Equal("", stash.LastError, "no LastError after withdraw");
            Check.Equal(10, stash.LastWithdrawn, "LastWithdrawn 10");
            Check.Equal(0, stash.LastDeposited, "LastDeposited cleared by Withdraw");
            Check.Equal(14, stash.Stash.count, "stash 14");
            Check.Equal(16, StashRules.UnitsOf(ash.crate, "herb"), "crate herb 6 + 10 = 16");
            Check.Equal(5, StashRules.UnitsOf(ash.crate, "bourbon"), "bourbon untouched");
            Check.Seq(new[] { "herb:10" }, withdrawn, "Withdrawn(herb, 10)");
            Check.Equal("Stash Locker \u2014 14/24", stash.GetPromptText(), "prompt 14/24");
            Check.Equal(30, stash.Stash.count + StashRules.UnitsOf(ash.crate, "herb"), "conservation: stash + crate herb == 30");
            Check.True(w.success && w.error.Length == 0, "CoreResult ok with empty error");

            // empty productId -> the stash's product
            w = stash.Withdraw("", 4);
            Check.True(w.success, "withdraw with empty productId uses the stash product");
            Check.Equal(10, stash.Stash.count, "stash 10");
            Check.Equal(20, StashRules.UnitsOf(ash.crate, "herb"), "crate herb 20");
            Check.Seq(new[] { "herb:10", "herb:4" }, withdrawn, "Withdrawn(herb, 4)");

            // too many: Core's error, nothing moves
            w = stash.Withdraw("herb", 99);
            Check.False(w.success, "withdraw 99 refused");
            Check.Equal("not enough 'herb' in stash 'stash_1': need 99, have 10", stash.LastError, "Core's stock error");
            Check.Equal(10, stash.Stash.count, "stash unchanged");
            Check.Equal(20, StashRules.UnitsOf(ash.crate, "herb"), "crate unchanged");
            Check.Equal(0, stash.LastWithdrawn, "LastWithdrawn reset on failure");

            // wrong product: Core's product-lock error
            w = stash.Withdraw("bourbon", 1);
            Check.False(w.success, "withdraw wrong product refused");
            Check.Equal("stash 'stash_1' holds 'herb'", stash.LastError, "Core's product lock error");
            Check.Equal(10, stash.Stash.count, "stash unchanged");

            // count <= 0 and unknown product
            w = stash.Withdraw("herb", 0);
            Check.False(w.success, "withdraw 0 refused");
            Check.Equal("count must be at least 1", stash.LastError, "count error");
            w = stash.Withdraw("caviar", 1);
            Check.False(w.success, "withdraw unknown product refused");
            Check.Equal("unknown product: 'caviar'", stash.LastError, "Core's unknown product error");

            // deposit refills the stash up to free capacity (free 14, crate herb 20) -> 14 more
            stash.Interact();
            Check.True(stash.LastResult.success, "refill deposit ok");
            Check.Equal(14, stash.LastDeposited, "deposited min(free 14, crate 20)");
            Check.Equal(24, stash.Stash.count, "stash full again 24");
            Check.Equal(6, StashRules.UnitsOf(ash.crate, "herb"), "crate herb back to 6");
            Check.Equal(30, stash.Stash.count + StashRules.UnitsOf(ash.crate, "herb"), "conservation holds after refill");

            // stash holds herb, crate has only bourbon -> no herb to deposit (Core not asked with the other product)
            StashRules.RemoveUnits(ash.crate, "herb", 6);
            stash.Withdraw("herb", 1);                      // free 1 slot (stash 23); crate herb now 1
            StashRules.RemoveUnits(ash.crate, "herb", 1);   // crate herb 0
            Check.Equal(0, StashRules.UnitsOf(ash.crate, "herb"), "crate herb drained");
            stash.Interact();
            Check.False(stash.LastResult.success, "no herb in crate: deposit fails");
            Check.Equal("Nothing in the crate to stash.", stash.LastError, "nothing to deposit (stash product herb)");
            Check.Equal(5, StashRules.UnitsOf(ash.crate, "bourbon"), "bourbon still in the crate, untouched");
            Check.Equal(23, stash.Stash.count, "stash unchanged");

            // explicit serialized productId that differs from the stash's product -> local holds message (same as Core's)
            SetField(stash, "productId", "bourbon");
            stash.Interact();
            Check.False(stash.LastResult.success, "explicit bourbon refused while the stash holds herb");
            Check.Equal("stash 'stash_1' holds 'herb'", stash.LastError, "holds message");
            Check.Equal(23, stash.Stash.count, "stash unchanged");
            Check.Equal(5, StashRules.UnitsOf(ash.crate, "bourbon"), "bourbon untouched");

            // drain the stash completely, then withdraw again -> Core error
            SetField(stash, "productId", "");
            w = stash.Withdraw("herb", 23);
            Check.True(w.success, "withdraw all 23");
            Check.Equal(0, stash.Stash.count, "stash empty");
            Check.Equal(23, StashRules.UnitsOf(ash.crate, "herb"), "all herb back in the crate");
            w = stash.Withdraw("herb", 1);
            Check.False(w.success, "withdraw from empty stash refused");
            Check.Equal("not enough 'herb' in stash 'stash_1': need 1, have 0", stash.LastError, "Core's empty-stash error");
            // 30 initial herb - 7 units the test removed from the crate to simulate a drained crate = 23 left in the system
            Check.Equal(23, stash.Stash.count + StashRules.UnitsOf(ash.crate, "herb"), "final conservation 23 (30 - 7 test-removed)");
        }

        private static void Stash_Kinds_Prompts_WarehouseHours_RoomTrunkCapacities()
        {
            GameManager gm = NewGame();                     // tick 7 = 07:00 Morning (warehouse shut)
            CityState ash = gm.State.FindCity("ashford");
            BottleStocks.Add(ash.crate, "herb", 100, 100);

            // room (12)
            StashContainerInteractable room = NewStash("Hands_RoomStash", "room");
            Check.Equal("Open the room stash", room.GetPromptText(), "room open prompt");
            room.Interact();
            Check.Equal("stash_1", room.StashId, "room stash id");
            Check.Equal("room", room.Stash.kind, "room kind");
            Check.Equal(12, room.Stash.capacity, "room capacity from BalanceConfig.stashCapacityRoom");
            Check.Equal(12, room.LastDeposited, "room deposit 12");
            Check.Equal("Room Stash \u2014 12/12", room.GetPromptText(), "room status line");

            // trunk (40)
            StashContainerInteractable trunk = NewStash("Hands_Trunk", "trunk");
            Check.Equal("Open the trunk", trunk.GetPromptText(), "trunk open prompt");
            trunk.Interact();
            Check.Equal("stash_2", trunk.StashId, "trunk stash id");
            Check.Equal(40, trunk.Stash.capacity, "trunk capacity from BalanceConfig.stashCapacityTrunk");
            Check.Equal(40, trunk.LastDeposited, "trunk deposit 40");
            Check.Equal("Trunk \u2014 40/40", trunk.GetPromptText(), "trunk status line");

            // warehouse (200): closed outside Dusk (18:00-21:00)
            StashContainerInteractable wh = NewStash("Hands_WarehouseStash", "warehouse");
            Check.Equal("Warehouse closed \u2014 opens 18:00", wh.GetPromptText(), "warehouse closed prompt at 07:00");
            wh.Interact();
            Check.False(wh.LastResult.success, "warehouse Interact refused when closed");
            Check.Equal("The warehouse is open 18:00 to 21:00.", wh.LastError, "warehouse shut refusal (§5 #4)");
            Check.Equal("", wh.StashId, "no stash created while the warehouse is closed");
            Check.Equal(0, gm.Stashes.Count - 2, "no extra stash in the state");

            AtTick(gm, 18);                                 // 18:00 Dusk: warehouse open
            Check.True(gm.IsWarehouseOpenNow, "18:00: IsWarehouseOpenNow true");
            Check.Equal("Open the warehouse stash", wh.GetPromptText(), "warehouse open prompt at 18:00");
            wh.Interact();
            Check.True(wh.LastResult.success, "warehouse deposit ok in Dusk");
            Check.Equal("stash_3", wh.StashId, "warehouse stash id");
            Check.Equal(200, wh.Stash.capacity, "warehouse capacity from BalanceConfig.stashCapacityWarehouse");
            Check.Equal(48, wh.LastDeposited, "warehouse deposit 100 - 12 - 40 = 48");
            Check.Equal("Warehouse Stash \u2014 48/200", wh.GetPromptText(), "warehouse status line");

            AtTick(gm, 20);                                 // 20:00 still Dusk
            Check.Equal("Warehouse Stash \u2014 48/200", wh.GetPromptText(), "still open at 20:00");
            AtTick(gm, 21);                                 // 21:00 Curfew: shut
            Check.Equal("Warehouse closed \u2014 opens 18:00", wh.GetPromptText(), "closed at 21:00");
            wh.Interact();
            Check.Equal("The warehouse is open 18:00 to 21:00.", wh.LastError, "deposit refused at 21:00");
            CoreResult w = wh.Withdraw("herb", 1);
            Check.False(w.success, "warehouse Withdraw also refused outside Dusk");
            Check.Equal("The warehouse is open 18:00 to 21:00.", wh.LastError, "withdraw refused message");
            Check.Equal(48, wh.Stash.count, "warehouse stash unchanged");
            Check.Equal(0, wh.LastWithdrawn, "LastWithdrawn 0");

            AtTick(gm, 18);                                 // next Dusk
            w = wh.Withdraw("herb", 8);
            Check.True(w.success, "warehouse Withdraw ok in Dusk");
            Check.Equal(40, wh.Stash.count, "warehouse stash 40 after withdrawing 8");
            Check.Equal("Warehouse Stash \u2014 40/200", wh.GetPromptText(), "prompt 40/200");

            // capacities come from BalanceConfig (no hardcoded numbers)
            BalanceConfig cfg = NewConfig();
            cfg.stashCapacityLocker = 8;
            cfg.stashCapacityRoom = 4;
            cfg.stashCapacityTrunk = 6;
            cfg.stashCapacityWarehouse = 10;
            gm = NewGame(cfg);
            BottleStocks.Add(gm.State.FindCity("ashford").crate, "herb", 100, 50);
            StashContainerInteractable small = NewStash("SmallLocker", "locker");
            small.Interact();
            Check.Equal(8, small.Stash.capacity, "locker capacity from config (8)");
            Check.Equal(8, small.LastDeposited, "deposited 8");
            Check.Equal("Stash Locker \u2014 8/8", small.GetPromptText(), "custom capacity status line");
        }

        private static void Stash_EdgeCases_NoGame_UnknownKind_NewStateRecreate()
        {
            // no game
            StashContainerInteractable stash = NewStash("Hands_StashLocker", null);
            SetInstance(null);
            Check.Equal("", stash.GetPromptText(), "no game -> empty prompt");
            stash.Interact();
            Check.Equal("no active game", stash.LastError, "no game Interact LastError");
            Check.False(stash.LastResult.success, "no game Interact fail");
            CoreResult w = stash.Withdraw("herb", 1);
            Check.False(w.success, "no game Withdraw fail");
            Check.Equal("no active game", stash.LastError, "no game Withdraw LastError");
            Check.True(stash.Stash == null, "no game -> Stash null");

            GameManager gm = NewGame();

            // Withdraw before any stash exists
            stash = NewStash("Hands_StashLocker", "locker");
            w = stash.Withdraw("herb", 1);
            Check.False(w.success, "withdraw before creation fails");
            Check.Equal("no stash yet", stash.LastError, "no stash yet");
            Check.Equal("", stash.StashId, "StashId still empty after a failed Withdraw");

            // fresh stash with an empty crate, then Withdraw("", n) -> "The stash is empty."
            stash.Interact();                               // creates stash_1 (no crate units)
            Check.Equal("stash_1", stash.StashId, "created even with an empty crate");
            Check.Equal("Nothing in the crate to stash.", stash.LastError, "nothing to deposit when empty");
            w = stash.Withdraw("", 1);
            Check.False(w.success, "withdraw from fresh empty stash refused");
            Check.Equal("The stash is empty.", stash.LastError, "stash empty copy");

            // unknown kind
            StashContainerInteractable bad = NewStash("BadKind", "crate");
            Check.Equal("Open the stash", bad.GetPromptText(), "unknown kind open prompt");
            bad.Interact();
            Check.False(bad.LastResult.success, "unknown kind refused");
            Check.Equal("unknown stash kind: 'crate'", bad.LastError, "Core's unknown kind error");
            Check.Equal("", bad.StashId, "no stash id assigned on failure");

            // unknown explicit city
            StashContainerInteractable badCity = NewStash("BadCity", "locker");
            SetField(badCity, "cityId", "atlantis");
            Check.Equal("Open the stash locker", badCity.GetPromptText(), "unknown city prompt");
            badCity.Interact();
            Check.False(badCity.LastResult.success, "unknown city refused");
            Check.Equal("unknown city: 'atlantis'", badCity.LastError, "Core's unknown city error");
            Check.Equal("", badCity.StashId, "no stash id on failure");

            // explicit unknown stashId is treated as missing and replaced by the newly created id
            StashContainerInteractable stale = NewStash("Stale", "locker");
            SetField(stale, "stashId", "stash_7");
            Check.Equal("Open the stash locker", stale.GetPromptText(), "stale id -> open prompt");
            BottleStocks.Add(gm.State.FindCity("ashford").crate, "herb", 100, 3);
            stale.Interact();
            Check.Equal("stash_2", stale.StashId, "stale id replaced by the created stash id (after stash_1)");
            Check.Equal(3, stale.LastDeposited, "deposited 3");
            Check.Equal(3, stale.Stash.count, "stash count 3");

            // New Game replaces the state: the serialized id is gone -> prompt back to open, next Interact re-creates
            List<string> created = new List<string>();
            stale.Created += delegate(string id) { created.Add(id); };
            gm.NewGame();
            Check.True(stale.Stash == null, "after NewGame the serialized stash id is not in the new state");
            Check.Equal("Open the stash locker", stale.GetPromptText(), "prompt back to Open the stash locker");
            BottleStocks.Add(gm.State.FindCity("ashford").crate, "herb", 100, 2);
            stale.Interact();
            Check.Equal("stash_1", stale.StashId, "re-created as stash_1 in the new state");
            Check.Seq(new[] { "stash_1" }, created, "Created raised again for the re-created stash");
            Check.Equal(2, stale.Stash.count, "deposited 2 in the new state");
            Check.Equal("Stash Locker \u2014 2/24", stale.GetPromptText(), "prompt 2/24");
        }

        // =================================================================== static source checks

        private static string CodeOnly(string source)
        {
            return string.Join("\n", Array.FindAll(source.Split('\n'), line => !line.TrimStart().StartsWith("//")));
        }

        private static void Static_HandsSources_NoStateWrites_GatesWired()
        {
            string trashSrc = ReadSource("Gameplay/Interactables/Hands/TrashCollectorInteractable.cs");
            string stashSrc = ReadSource("Gameplay/Interactables/Hands/StashContainerInteractable.cs");
            string formatSrc = ReadSource("Gameplay/Economy/HandsPromptFormat.cs");
            string tickerSrc = ReadSource("Gameplay/Economy/WorldTicker.cs");
            string cycleHudSrc = ReadSource("UI/WorldCycleHud.cs");
            string hudControllerSrc = ReadSource("UI/HudController.cs");
            string hudFormatSrc = ReadSource("UI/HudFormat.cs");
            string shopSrc = ReadSource("Gameplay/Interactables/ShopCounterInteractable.cs");

            // formatter stays pure BCL (no UnityEngine, no Core, no WorldUI)
            Check.True(formatSrc.StartsWith("using System;\nusing System.Globalization;\n"), "HandsPromptFormat uses only System + System.Globalization");
            string formatCode = string.Join("\n", Array.FindAll(formatSrc.Split('\n'), line => !line.TrimStart().StartsWith("//")));
            Check.False(formatCode.Contains("UnityEngine"), "HandsPromptFormat code has no UnityEngine");
            Check.False(formatCode.Contains("Underlord.Core"), "HandsPromptFormat code has no Core dependency");
            Check.False(formatSrc.Contains("using Underlord.Gameplay.WorldUI"), "HandsPromptFormat does not depend on WorldUI at runtime");

            // hands interactables never write state directly, no dice / clocks
            string[] hands = { CodeOnly(trashSrc), CodeOnly(stashSrc) };
            string[] forbidden = { "dirtyCash", "cleanCash", "AddDirtyCash", "AddCleanCash", "AddBottle", "AddProductUnits", ".waste =", ".care =", ".count =", ".productId =", ".capacity =", "StashRules.RemoveUnits", "StashRules.Add", "RemoveUnits", "System.Random", "DateTime", "Guid" };
            for (int i = 0; i < hands.Length; i++)
            {
                for (int k = 0; k < forbidden.Length; k++)
                {
                    Check.False(hands[i].Contains(forbidden[k]), (i == 0 ? "TrashCollector" : "StashContainer") + " code must not contain '" + forbidden[k] + "'");
                }
            }
            Check.True(trashSrc.Contains("TryCollectTrashSite(") && trashSrc.Contains("TryCollectTrash("), "TrashCollector calls GameManager.TryCollectTrashSite / TryCollectTrash");
            Check.True(trashSrc.Contains("IsShopOpenNow") == false, "trash collector is not shop-gated");
            Check.True(stashSrc.Contains("TryCreateStash(") && stashSrc.Contains("TryDepositStash(") && stashSrc.Contains("TryWithdrawStash("), "StashContainer calls TryCreateStash / TryDepositStash / TryWithdrawStash");
            Check.True(stashSrc.Contains("IsWarehouseOpenNow"), "StashContainer gates the warehouse kind by IsWarehouseOpenNow");
            Check.True(trashSrc.Contains("RequireComponent(typeof(BoxCollider))") && stashSrc.Contains("RequireComponent(typeof(BoxCollider))"), "both hands interactables require a BoxCollider");
            Check.True(trashSrc.Contains("IInteractable") && stashSrc.Contains("IInteractable"), "both hands interactables implement IInteractable");
            Check.True(trashSrc.Contains("GetPromptText()") && trashSrc.Contains("void Interact()"), "TrashCollector exposes GetPromptText + Interact");
            Check.True(stashSrc.Contains("public CoreResult Withdraw("), "StashContainer exposes public Withdraw(productId, count)");
            Check.True(trashSrc.Contains("public event Action<int, int> Collected") && stashSrc.Contains("public event Action<string, int> Deposited") && stashSrc.Contains("public event Action<string, int> Withdrawn"), "events present");

            // shop hours gate wired
            Check.True(shopSrc.Contains("IsShopOpenNow"), "ShopCounterInteractable consults IsShopOpenNow");
            Check.True(shopSrc.Contains("HandsPromptFormat.ShopClosed(") && shopSrc.Contains("HandsPromptFormat.ShopShut("), "ShopCounterInteractable uses HandsPromptFormat copy");
            Check.True(shopSrc.Contains("if (!manager.IsShopOpenNow)"), "ShopCounterInteractable.Interact refuses while shut");

            // ticker lock + sleep jump wired
            Check.True(tickerSrc.Contains("public bool IsLocked"), "WorldTicker.IsLocked exists");
            Check.True(tickerSrc.Contains("return gm.IsClockLocked;"), "WorldTicker.IsLocked reads GameManager.IsClockLocked");
            Check.True(tickerSrc.Contains("!running || IsLocked || IsBlocked"), "WorldTicker.IsPaused includes IsLocked");
            Check.True(tickerSrc.Contains("if (IsLocked) return;"), "WorldTicker.Update holds while locked");
            Check.True(tickerSrc.Contains("GameEvents.OnTimeChanged += HandleTimeChanged") && tickerSrc.Contains("GameEvents.OnTimeChanged -= HandleTimeChanged"), "WorldTicker subscribes/unsubscribes OnTimeChanged");
            Check.True(tickerSrc.Contains("advanced = gm.AdvanceTick();") && tickerSrc.Contains("if (!advanced) return false;"), "WorldTicker checks the bool AdvanceTick() result");
            Check.True(tickerSrc.Contains("private static bool IsBlockerOpen(") && tickerSrc.Contains("GetProperty(\"IsVisible\""), "main's IsVisible-aware IsBlockerOpen patch kept");
            Check.False(tickerSrc.Contains("curfew") && tickerSrc.Contains("SecondsPerTick"), "no invented curfew pacing (BalanceConfig has no curfew seconds/tick tunable)");

            // HUD pieces
            Check.True(cycleHudSrc.Contains("\"SLEEP\"") && cycleHudSrc.Contains("PauseSleep"), "WorldCycleHud PauseTokens include SLEEP");
            Check.True(cycleHudSrc.Contains("LOCKED \\u00B7 SLEEP \\u2014 go to bed"), "WorldCycleHud locked phase line");
            Check.True(cycleHudSrc.Contains("if (ticker != null && ticker.IsLocked) return PauseSleep;"), "WorldCycleHud shows PAUSED · SLEEP while locked");
            Check.True(hudFormatSrc.Contains("public static string DayClockWithPhase(") && hudFormatSrc.Contains("public static string PhaseHint("), "HudFormat PhaseHint / DayClockWithPhase present");
            Check.True(hudFormatSrc.Contains("ScheduleRules.PhaseOf(tick, cfg)"), "HudFormat uses the Core ScheduleRules phase");
            Check.True(hudControllerSrc.Contains("HudFormat.DayClockWithPhase(tick, config)"), "HudController day clock uses the phase suffix");
        }
    }
}
