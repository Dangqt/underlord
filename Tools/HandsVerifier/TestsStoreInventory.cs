using System;
using System.Collections.Generic;
using Underlord.Core;
using Underlord.Gameplay;
using Underlord.UI;
using UnityEngine;

namespace Underlord.HandsVerifier
{
    /// <summary>
    /// Store-inventory regression tests on the REAL shop counter + the REAL display view-models:
    ///   - ShopCounterInteractable.BuyOffer (the exact method VendorScreenUI.BuySelected calls)
    ///     buys bottles and ingredients into State.player.bottles / State.player.ingredients,
    ///     pays dirty cash first, and raises OnBottlesChanged / OnIngredientsChanged;
    ///   - HotbarFormat.Slots / HotbarFormat.Pouch / InventoryFormat row + capacity read-outs
    ///     include the just-bought bottle and mix-in (what HotbarHudUI / InventoryUI paint);
    ///   - a refusal (hotbar full / ingredient cap) refunds the exact dirty/clean split and
    ///     leaves the inventory untouched;
    ///   - InventoryFormat.HiddenBottles / ExtraBottlesLine report carried stacks beyond the 8
    ///     hotbar cards (slot-less configs) instead of silently hiding them.
    /// </summary>
    public static partial class Tests
    {
        private static void RegisterStoreInventory(List<KeyValuePair<string, Action>> l)
        {
            l.Add(T("StoreInventory_BuyOffer_BottlesAndIngredients_StateEventsAndDisplay", StoreInventory_BuyOffer_BottlesAndIngredients_StateEventsAndDisplay));
            l.Add(T("StoreInventory_BuyOffer_RefusalRefundsSplit_AndIngredientCap", StoreInventory_BuyOffer_RefusalRefundsSplit_AndIngredientCap));
            l.Add(T("StoreInventory_InventoryFormat_OverflowLine", StoreInventory_InventoryFormat_OverflowLine));
        }

        private static void StoreInventory_BuyOffer_BottlesAndIngredients_StateEventsAndDisplay()
        {
            GameManager gm = NewGame();                        // dirty $500, clean $200, tick 7
            AtTick(gm, 8);                                     // 08:00 — shops open
            AssertOpen(gm);
            ShopCounterInteractable shop = Attach<ShopCounterInteractable>("HardwareCounter");

            List<int> bottleEvents = new List<int>();
            List<string> ingredientIds = new List<string>();
            List<int> ingredientCounts = new List<int>();
            GameEvents.OnBottlesChanged += delegate(int carried, int crate) { bottleEvents.Add(carried); };
            GameEvents.OnIngredientsChanged += delegate(string id, int count) { ingredientIds.Add(id); ingredientCounts.Add(count); };

            // Offer 0 = base bottle (first catalog product "herb", $20), offer 1 = first ingredient ("chili", $5).
            int bottlesBought = shop.BuyOffer(gm, 0, 2);
            Check.Equal(2, bottlesBought, "BuyOffer bought 2 base bottles");
            Check.Equal("", shop.LastError ?? "", "no error after the bottle purchase");
            Check.Equal(2, shop.PurchasesCompleted, "PurchasesCompleted 2");
            Check.Equal(20, shop.LastPricePaid, "LastPricePaid last unit $20");
            Check.Equal(460, gm.State.player.dirtyCash, "dirty cash paid first: 500 - 40");
            Check.Equal(200, gm.State.player.cleanCash, "clean cash untouched");
            Check.Equal(2, gm.BottleCount, "BottleCount grew");
            Check.Equal(1, gm.State.player.bottles.Count, "one merged bottle stack in State.player.bottles");
            Check.Equal("herb", gm.State.player.bottles[0].productId, "bought product id stored");
            Check.Equal(2, gm.State.player.bottles[0].count, "bought bottle count stored");
            Check.Equal(100, gm.State.player.bottles[0].qualityPercent, "bought bottle quality stored");

            int mixInsBought = shop.BuyOffer(gm, 1, 3);
            Check.Equal(3, mixInsBought, "BuyOffer bought 3 ingredients");
            Check.Equal("", shop.LastError ?? "", "no error after the ingredient purchase");
            Check.Equal(5, shop.PurchasesCompleted, "PurchasesCompleted 5");
            Check.Equal(5, shop.LastPricePaid, "LastPricePaid last unit $5");
            Check.Equal(445, gm.State.player.dirtyCash, "dirty cash: 460 - 15");
            Check.Equal(3, gm.GetIngredientCount("chili"), "ingredient count grew");
            Check.Equal(1, gm.State.player.ingredients.Count, "one ingredient stack in State.player.ingredients");
            Check.Equal("chili", gm.State.player.ingredients[0].ingredientId, "bought ingredient id stored");
            Check.Equal(3, gm.State.player.ingredients[0].count, "bought ingredient count stored");

            // Events fired so the HUD / bag repaint immediately (no reopen needed).
            Check.Equal(2, bottleEvents.Count, "OnBottlesChanged once per bottle unit");
            Check.Equal(1, bottleEvents[0], "first bottle event carried=1");
            Check.Equal(2, bottleEvents[1], "second bottle event carried=2");
            Check.Equal(3, ingredientIds.Count, "OnIngredientsChanged once per ingredient unit");
            Check.Equal("chili", ingredientIds[0], "ingredient event id");
            Check.Equal(1, ingredientCounts[0], "ingredient event count 1");
            Check.Equal(2, ingredientCounts[1], "ingredient event count 2");
            Check.Equal(3, ingredientCounts[2], "ingredient event count 3");

            // Hotbar read-out (what HotbarHudUI draws): the bought bottle is in cell 0, the mix-in is a pouch chip.
            List<HotbarSlot> slots = HotbarFormat.Slots(gm);
            Check.True(slots != null && slots.Count == 8, "hotbar view-model has 8 cells");
            Check.False(slots[0].Empty, "hotbar cell 0 is filled after the purchase");
            Check.Equal("herb", slots[0].ProductId, "hotbar cell 0 shows the bought product");
            Check.Equal(2, slots[0].Count, "hotbar cell 0 count is 2");
            Check.Equal(100, slots[0].Quality, "hotbar cell 0 quality is 100");
            Check.True(slots[1].Empty, "no other cell filled");
            PouchView pouch = HotbarFormat.Pouch(gm);
            Check.True(pouch.Visible, "ingredient pouch visible after buying mix-ins");
            Check.Equal(1, pouch.Chips.Count, "one pouch chip");
            Check.Equal("chili", pouch.Chips[0].IngredientId, "pouch chip is the bought ingredient");
            Check.Equal(3, pouch.Chips[0].Count, "pouch chip count 3");
            Check.Equal("\u00D73", pouch.Chips[0].CountText, "pouch chip count text");
            Check.Equal("Chili", pouch.Chips[0].Name, "pouch chip display name");
            Check.Equal(3, pouch.TotalCount, "pouch total count 3");

            // Inventory screen read-outs (what InventoryUI paints) from the same state.
            Check.Equal("1 / 8 hotbar slots \u00B7 2 bottles \u00B7 3 mix-ins",
                InventoryFormat.CapacityLine(gm.State.player.bottles.Count, 8, gm.BottleCount, gm.IngredientTotal),
                "inventory capacity line includes the bought stock");
            InventoryBottleRow row = InventoryFormat.MakeBottleRow(0, gm.State.player.bottles[0].productId, "Herb",
                gm.State.player.bottles[0].qualityPercent, gm.State.player.bottles[0].packageTier, null,
                gm.State.player.bottles[0].count, true);
            Check.False(row.isEmpty, "inventory bottle row is filled");
            Check.Equal("Herb", row.name, "inventory bottle row name");
            Check.Equal("Q100", row.qualityLabel, "inventory bottle row quality badge");
            Check.Equal("\u00D72", row.countText, "inventory bottle row count");
            Check.Equal("\u00D72 \u00B7 Plain", row.metaLine, "inventory bottle row meta");
            InventoryIngredientRow mixIn = InventoryFormat.MakeIngredientRow(
                gm.State.player.ingredients[0].ingredientId, "Chili",
                gm.State.player.ingredients[0].count, gm.IngredientCapacityPerKind);
            Check.Equal("Chili \u00D73 / 20", mixIn.rowLine, "inventory mix-in row line");
            Check.Equal("Chili", mixIn.name, "inventory mix-in row name");
            Check.Equal(3, mixIn.count, "inventory mix-in row count");

            // The wallet line the bag/vendor show reflects the dirty-first payment.
            Check.Equal("Clean $200 \u00B7 Dirty $445", InventoryFormat.WalletLine(gm.State.player.cleanCash, gm.State.player.dirtyCash),
                "wallet line after purchases");
        }

        private static void StoreInventory_BuyOffer_RefusalRefundsSplit_AndIngredientCap()
        {
            BalanceConfig cfg = NewConfig();
            cfg.startingDirtyCash = 5;                         // less than one $20 bottle: dirty + clean split
            cfg.startingCleanCash = 200;
            GameManager gm = NewGame(cfg);
            AtTick(gm, 8);
            AssertOpen(gm);

            // Fill all 8 hotbar slots with distinct herb qualities (harvest quality, any value in (0, 1.2]).
            float[] qualities = { 0.45f, 0.5f, 0.6f, 0.7f, 0.8f, 0.9f, 1.1f, 1.2f };
            for (int i = 0; i < qualities.Length; i++)
            {
                Check.True(gm.AddBottle("herb", qualities[i]).success, "fill slot " + i);
            }
            Check.Equal(8, gm.State.player.bottles.Count, "hotbar full (8 stacks)");
            int bottlesBefore = gm.BottleCount;
            int dirtyBefore = gm.State.player.dirtyCash;
            int cleanBefore = gm.State.player.cleanCash;
            Check.Equal(5, dirtyBefore, "fixture: dirty $5");
            int bottleEvents = 0;
            GameEvents.OnBottlesChanged += delegate(int carried, int crate) { bottleEvents++; };

            ShopCounterInteractable shop = Attach<ShopCounterInteractable>("HardwareCounter");
            // Base offer = herb at quality 1.0 -> plain Q100 is not one of the 8 keys, so it needs a
            // 9th slot: TrySpend takes dirty $5 + clean $15, Core refuses "hotbar slots full (8)",
            // and the counter refunds the exact split.
            int bought = shop.BuyOffer(gm, 0, 1);
            Check.Equal(0, bought, "hotbar-full purchase bought nothing");
            Check.True((shop.LastError ?? "").IndexOf("hotbar slots full", StringComparison.Ordinal) >= 0, "refusal names the full hotbar: " + shop.LastError);
            Check.Equal(dirtyBefore, gm.State.player.dirtyCash, "dirty refunded exactly");
            Check.Equal(cleanBefore, gm.State.player.cleanCash, "clean refunded exactly");
            Check.Equal(bottlesBefore, gm.BottleCount, "inventory unchanged by the refused purchase");
            Check.Equal(8, gm.State.player.bottles.Count, "still 8 stacks");
            Check.Equal(0, bottleEvents, "no OnBottlesChanged on the refused purchase");
            Check.Equal(0, shop.PurchasesCompleted, "PurchasesCompleted still 0");

            // Ingredient cap: BuyOffer stops at ingredientCapPerKind and never charges beyond it.
            int cap = gm.IngredientCapacityPerKind;
            int beforeIngredientCash = gm.State.player.dirtyCash + gm.State.player.cleanCash;
            int boughtIngredients = shop.BuyOffer(gm, 1, cap + 5);
            Check.Equal(cap, boughtIngredients, "bought up to the ingredient cap");
            Check.Equal(cap, gm.GetIngredientCount("chili"), "ingredient stock == cap");
            Check.True((shop.LastError ?? "").IndexOf("cap reached", StringComparison.Ordinal) >= 0, "refusal names the cap: " + shop.LastError);
            Check.Equal(beforeIngredientCash - cap * 5, gm.State.player.dirtyCash + gm.State.player.cleanCash, "only the units that fit were charged");
            int afterCapCash = gm.State.player.dirtyCash + gm.State.player.cleanCash;
            int overCap = shop.BuyOffer(gm, 1, 1);
            Check.Equal(0, overCap, "over-cap unit refused");
            Check.Equal(afterCapCash, gm.State.player.dirtyCash + gm.State.player.cleanCash, "no cash taken on the cap refusal");
            Check.Equal(cap, gm.GetIngredientCount("chili"), "stock unchanged on the cap refusal");
        }

        private static void StoreInventory_InventoryFormat_OverflowLine()
        {
            Check.Equal(0, InventoryFormat.HiddenBottles(0), "no stacks: no overflow");
            Check.Equal(0, InventoryFormat.HiddenBottles(8), "8 stacks fit the 8 cards");
            Check.Equal(1, InventoryFormat.HiddenBottles(9), "9 stacks -> 1 hidden");
            Check.Equal(4, InventoryFormat.HiddenBottles(12), "12 stacks -> 4 hidden");
            Check.Equal(0, InventoryFormat.HiddenBottles(12, 0), "no visible slots -> no overflow line");
            Check.Equal("+0 more bottles", InventoryFormat.ExtraBottlesLine(0), "overflow line zero");
            Check.Equal("+1 more bottle", InventoryFormat.ExtraBottlesLine(1), "overflow line singular");
            Check.Equal("+3 more bottles", InventoryFormat.ExtraBottlesLine(3), "overflow line plural");
            Check.Equal("+0 more bottles", InventoryFormat.ExtraBottlesLine(-2), "negative clamps to 0");
        }

        private static void AssertOpen(GameManager gm)
        {
            Check.True(gm.IsShopOpenNow, "fixture: shops open at tick 8");
        }
    }
}
