using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Underlord.Core;
using Underlord.Gameplay;
using Underlord.UI;

namespace Underlord.Tests.PlayMode
{
    /// <summary>
    /// T-048: PlayMode integration test of the CORE LOOP in the real City_Ashford scene, driving the
    /// real wired components (ShopCounterInteractable, MixStation, BackRoomCrateInteractable,
    /// SalePoint, SaleCounterInteractable, CustomerSpawner/CustomerBrain) against the real Core
    /// (GameManager). No UI clicks, no input devices: the public component API is called directly.
    ///
    /// Every test: deletes save.json, loads City_Ashford, disables the CoreTickDriver (so the wall
    /// clock cannot tick the world mid-test), calls GameManager.Instance.NewGame() for a clean
    /// state, drives the component steps and asserts on Core state.
    ///
    /// Dependencies on the T-047 fixes (Rocco):
    ///   - MixStation.Interact() in Ready collects the bottle into the GameManager inventory
    ///     (GameManager.AddBottle(batch)) and returns the station to Empty.
    ///   - BackRoomCrateInteractable.Interact() assigns Darlene to the crate's city
    ///     (TryAssignUnderling("darlene", cityId)) before collecting.
    /// If T-047 has not landed, CoreLoop_Buy_Mix_Collect / CoreLoop_Darlene_Assign_Produce_Collect
    /// fail on exactly those steps with a message naming the missing behaviour.
    /// </summary>
    public class CoreLoopPlayModeTests
    {
        private const string SceneName = "City_Ashford";
        private const string SaveFileName = "save.json";

        [SetUp]
        public void SetUp()
        {
            string savePath = Path.Combine(Application.persistentDataPath, SaveFileName);
            if (File.Exists(savePath)) File.Delete(savePath);
        }

        private static T FindFirst<T>() where T : Object
        {
            T[] found = UnityEngine.Object.FindObjectsByType<T>(FindObjectsSortMode.None);
            return found.Length > 0 ? found[0] : null;
        }

        // ------------------------------------------------------------------ 1 · buy -> mix -> collect

        [UnityTest]
        public IEnumerator CoreLoop_Buy_Mix_Collect()
        {
            Assert.IsTrue(Application.CanStreamedLevelBeLoaded(SceneName), "Scene '" + SceneName + "' is not in Build Settings.");
            SceneManager.LoadScene(SceneName, LoadSceneMode.Single);
            for (int i = 0; i < 5; i++) yield return null;
            // Main menu = Layer 2 (Meta): while the Title is up the screen stack holds Time.timeScale at 0 and the world is
            // frozen. Dismiss it to enter gameplay (the pour / station updates advance on scaled time).
            TitleScreenUI title = FindFirst<TitleScreenUI>();
            if (title != null && title.IsVisible) title.Dismiss();
            yield return null;

            // Freeze the wall-clock tick driver: a deterministic day phase (tick 7 = Day 1, 07:00) and no surprise ticks.
            CoreTickDriver driver = FindFirst<CoreTickDriver>();
            Assert.IsNotNull(driver, "No CoreTickDriver in City_Ashford.");
            driver.enabled = false;

            // The real scripted pour below drives MixStation.SetPourHeld directly; MixStationInput would
            // overwrite it with "not pressed" every frame (no hardware input in a batch test), so mute it.
            foreach (MixStationInput input in UnityEngine.Object.FindObjectsByType<MixStationInput>(FindObjectsSortMode.None))
            {
                input.enabled = false;
            }

            GameManager gm = GameManager.Instance;
            Assert.IsNotNull(gm, "GameManager.Instance is null (CoreHost missing / database empty).");
            gm.NewGame();
            Assert.AreEqual(7L, gm.State.tickIndex, "NewGame should start at tick 7 (Day 1, 07:00).");
            // Wave A schedule: shops open 08:00-18:00; advance one hour from the 07:00 morning start before buying.
            gm.AdvanceTick();
            Assert.AreEqual(8L, gm.State.tickIndex, "AdvanceTick should move from 07:00 to 08:00 (shops open).");
            Assert.AreEqual(0, gm.BottleCount, "NewGame should start with no bottles carried.");
            Assert.AreEqual(0, gm.IngredientTotal, "NewGame should start with no ingredients.");

            ShopCounterInteractable shop = FindFirst<ShopCounterInteractable>();
            MixStation station = FindFirst<MixStation>();
            Assert.IsNotNull(shop, "No ShopCounterInteractable in City_Ashford.");
            Assert.IsNotNull(station, "No MixStation in City_Ashford.");
            Assert.AreEqual(MixStationState.Empty, station.State, "MixStation should start Empty after a fresh scene load.");

            ProductData product = gm.Catalog.FindProduct("bourbon");
            Assert.IsNotNull(product, "Catalog has no 'bourbon' product.");
            int baseCost = product.baseCost;

            // ---- buy the base bottle at the Hardware counter (Phase 2UI: the counter opens the Vendor Counter screen)
            VendorScreenUI vendor = FindFirst<VendorScreenUI>();
            Assert.IsNotNull(vendor, "No VendorScreenUI in City_Ashford (Phase 2 UI, wired on HUD_Canvas).");
            shop.Interact();
            Assert.IsTrue(vendor.IsOpen, "ShopCounterInteractable.Interact() should open the Vendor Counter screen (openScreenOnInteract).");
            Assert.AreEqual(vendor.OfferCount, shop.OfferCount, "Vendor screen offers should mirror the counter offers (base + ingredients).");
            Assert.IsTrue(shop.GetOffer(0).id == "bourbon" && !shop.GetOffer(0).isIngredient, "Offer 0 should be the base bottle (bourbon).");
            int cleanBefore = gm.State.player.cleanCash;
            vendor.Select(0);
            vendor.SelectBulk(0); // bulk x1
            Assert.IsTrue(vendor.BuySelected(), "Vendor BuySelected (base bottle) failed: " + vendor.Feedback);
            Assert.AreEqual("", shop.LastError, "Shop base bottle purchase failed: " + shop.LastError);
            Assert.AreEqual(1, gm.BottleCount, "After buying the base bottle the carried bottle count should be 1.");
            Assert.AreEqual(cleanBefore - baseCost, gm.State.player.cleanCash, "The base bottle should cost ProductData.baseCost (" + baseCost + ") from clean cash.");
            Assert.AreEqual(baseCost, shop.LastPricePaid, "shop.LastPricePaid should equal the base bottle cost.");

            // ---- buy 2 ingredients (offers 1 and 2: the ingredient rotation order after the base bottle)
            string[] boughtIngredients = new string[2];
            for (int k = 0; k < 2; k++)
            {
                int offerIndex = 1 + k;
                Assert.Less(offerIndex, shop.OfferCount, "Expected an ingredient offer at index " + offerIndex + ".");
                ShopCounterInteractable.VendorOffer offer = shop.GetOffer(offerIndex);
                Assert.IsTrue(offer.isIngredient, "Offer " + offerIndex + " should be an ingredient, got '" + offer.id + "'.");
                IngredientData ingredient = gm.Catalog.FindIngredient(offer.id);
                Assert.IsNotNull(ingredient, "Offer '" + offer.id + "' is not in catalog.ingredients.");
                int countBefore = gm.GetIngredientCount(offer.id);
                long cashBefore = (long)gm.State.player.cleanCash + gm.State.player.dirtyCash;
                vendor.Select(offerIndex);
                vendor.SelectBulk(0);
                Assert.IsTrue(vendor.BuySelected(), "Vendor BuySelected (ingredient '" + offer.id + "') failed: " + vendor.Feedback);
                Assert.AreEqual("", shop.LastError, "Shop ingredient purchase '" + offer.id + "' failed: " + shop.LastError);
                Assert.AreEqual(countBefore + 1, gm.GetIngredientCount(offer.id), "Ingredient '" + offer.id + "' should have increased by 1.");
                Assert.AreEqual(cashBefore - ingredient.cost, (long)gm.State.player.cleanCash + gm.State.player.dirtyCash, "Ingredient '" + offer.id + "' should cost its catalog cost (" + ingredient.cost + ").");
                boughtIngredients[k] = offer.id;
            }
            vendor.Close();
            Assert.IsFalse(vendor.IsOpen, "Vendor screen should close after buying.");
            Assert.IsTrue(gm.IngredientTotal >= 2, "Expected at least 2 ingredients in the inventory, got " + gm.IngredientTotal + ".");
            Assert.AreNotEqual(boughtIngredients[0], boughtIngredients[1], "The shop offers should include two different ingredients.");

            // ---- load base, pour it (hold pour), add a stocked ingredient
            Assert.IsTrue(station.LoadBase(), "MixStation.LoadBase() failed: " + station.LastError);
            Assert.AreEqual(MixStationState.BaseLoaded, station.State, "Station should be BaseLoaded after LoadBase().");
            Assert.AreEqual("bourbon", station.ProductId, "Station product should be 'bourbon'.");

            station.SetPourHeld(true);
            float pourDeadline = Time.realtimeSinceStartup + 10f;
            while (station.State == MixStationState.BaseLoaded && Time.realtimeSinceStartup < pourDeadline) yield return null;
            station.SetPourHeld(false);
            Assert.AreEqual(MixStationState.Adding, station.State, "Holding the pour should complete the base pour and move the station to Adding (LastError='" + station.LastError + "', prompt=" + station.Prompt + ").");

            string mixId = boughtIngredients[0];
            int mixStockBefore = gm.GetIngredientCount(mixId);
            Assert.IsTrue(mixStockBefore >= 1, "Expected at least 1 '" + mixId + "' in stock before adding it.");
            bool added = station.AddIngredient(mixId);
            Assert.IsTrue(added, "MixStation.AddIngredient('" + mixId + "') failed: " + station.LastError);
            Assert.AreEqual(mixStockBefore - 1, gm.GetIngredientCount(mixId), "Adding '" + mixId + "' should consume one unit of Core ingredient stock.");
            Assert.AreEqual(1, station.IngredientCount, "The station should hold 1 ingredient.");
            Assert.AreEqual(mixId, station.IngredientIds[0], "The station should hold the ingredient we added.");
            Assert.AreEqual(MixStationState.Adding, station.State, "Station should still be Adding after one ingredient.");

            // ---- shake and lock a Perfect (needle 0.5 -> quality 1.2)
            Assert.IsTrue(station.BeginShake(), "MixStation.BeginShake() failed: " + station.LastError);
            Assert.AreEqual(MixStationState.Shaking, station.State, "Station should be Shaking.");
            yield return null;
            Assert.IsTrue(station.LockShakeAt(0.5f), "MixStation.LockShakeAt(0.5) failed: " + station.LastError);
            Assert.AreEqual(MixStationState.Ready, station.State, "Station should be Ready after LockShakeAt.");
            Assert.AreEqual(ShakeStamp.Perfect, station.ShakeResult, "Marker 0.5 should stamp Perfect.");
            Assert.AreEqual(1.2f, station.LockedQuality, 1e-4f, "A Perfect shake should lock quality 1.2.");
            MixedBatch readyBatch = station.ReadyBatch;
            Assert.IsNotNull(readyBatch, "ReadyBatch is null while Ready.");
            Assert.AreEqual("bourbon", readyBatch.productId, "ReadyBatch.productId should be 'bourbon'.");
            Assert.AreEqual(1.2f, readyBatch.quality, 1e-4f, "ReadyBatch.quality should be 1.2.");
            int expectedPrice = MixCalculator.EvaluateAtTick(readyBatch, gm.Config, gm.Catalog, gm.State.tickIndex).price;
            Assert.IsTrue(expectedPrice > 0, "MixCalculator price of the ready batch should be > 0.");
            Assert.AreEqual(expectedPrice, station.EvaluatedPrice, "MixStation.EvaluatedPrice should be MixCalculator's price for the ready batch.");

            // ---- collect: MixStation.Interact() in Ready should put the bottle into the carried inventory
            int bottlesBeforeCollect = gm.BottleCount;
            station.Interact();
            Assert.AreEqual(bottlesBeforeCollect + 1, gm.BottleCount,
                "MixStation.Interact() in Ready did not collect the bottle into GameManager's inventory (T-047: Ready -> Collect -> GameManager.AddBottle(batch)); BottleCount before=" + bottlesBeforeCollect + ", after=" + gm.BottleCount + ", LastError='" + station.LastError + "'.");
            Assert.AreEqual(MixStationState.Empty, station.State, "Station should be Empty after collecting.");

            // The carried bottle keeps its recipe and quality: 1 plain bottle (quality 100) + 1 mixed bottle (quality 120, ingredient mixId).
            Assert.AreEqual(2, gm.BottleCount, "Expected the purchased plain bottle + the mixed bottle.");
            Assert.AreEqual(1, gm.BottleCountOf("bourbon", 1.2f, new[] { mixId }), "The carried inventory should hold 1 bottle of 'bourbon' at 1.2 with ingredient '" + mixId + "'.");
            Assert.AreEqual(1, gm.BottleCountOf("bourbon", 1.0f, new string[0]), "The purchased plain bottle (quality 1.0, no ingredients) should still be carried.");
            bool foundMixed = false;
            IReadOnlyList<BottleStock> bottles = gm.Bottles;
            for (int i = 0; i < bottles.Count; i++)
            {
                BottleStock b = bottles[i];
                if (b == null || b.productId != "bourbon" || b.qualityPercent != 120 || b.count < 1) continue;
                for (int j = 0; j < b.ingredientIds.Count; j++)
                {
                    if (b.ingredientIds[j] == mixId) foundMixed = true;
                }
            }
            Assert.IsTrue(foundMixed, "No carried BottleStock with productId 'bourbon', qualityPercent 120 and ingredient '" + mixId + "'.");
            Assert.IsTrue(MixCalculator.EvaluateAtTick(readyBatch, gm.Config, gm.Catalog, gm.State.tickIndex).valid, "The collected bottle must still be a valid, sellable MixedBatch.");
        }

        // ------------------------------------------------------------------ 2 · Darlene: assign -> produce -> collect

        [UnityTest]
        public IEnumerator CoreLoop_Darlene_Assign_Produce_Collect()
        {
            Assert.IsTrue(Application.CanStreamedLevelBeLoaded(SceneName), "Scene '" + SceneName + "' is not in Build Settings.");
            SceneManager.LoadScene(SceneName, LoadSceneMode.Single);
            for (int i = 0; i < 5; i++) yield return null;
            // Main menu = Layer 2 (Meta): while the Title is up the screen stack holds Time.timeScale at 0 and the world is
            // frozen. Dismiss it to enter gameplay (the pour / station updates advance on scaled time).
            TitleScreenUI title = FindFirst<TitleScreenUI>();
            if (title != null && title.IsVisible) title.Dismiss();
            yield return null;

            CoreTickDriver driver = FindFirst<CoreTickDriver>();
            Assert.IsNotNull(driver, "No CoreTickDriver in City_Ashford.");
            driver.enabled = false;

            GameManager gm = GameManager.Instance;
            Assert.IsNotNull(gm, "GameManager.Instance is null.");
            gm.NewGame();
            Assert.AreEqual("ashford", gm.State.player.currentCityId, "NewGame should start the player in Ashford.");

            // Buy the Rusty Spur for its seeded asking price ($300, dirty cash only) and recruit Darlene.
            gm.AddDirtyCash(300);
            CoreResult bought = gm.TryBuyBusiness("ashford_spur");
            Assert.IsTrue(bought.success, "TryBuyBusiness('ashford_spur') failed: " + bought.error);
            Assert.AreEqual(OwnerIds.Player, gm.State.FindBusiness("ashford_spur", out _).owner, "The Spur should now be player-owned.");
            Assert.AreEqual("reds", gm.GetCity("ashford").ownerFactionId, "Ashford should still be Reds-owned (no capture needed for Darlene).");
            CoreResult recruited = gm.TryRecruitWorker("darlene");
            Assert.IsTrue(recruited.success, "TryRecruitWorker('darlene') failed: " + recruited.error);
            UnderlingAssignment assignment = gm.FindAssignment("darlene");
            Assert.IsNotNull(assignment, "Darlene should be recruited.");
            Assert.AreEqual("", assignment.cityId, "Darlene should start unassigned.");

            BackRoomCrateInteractable crate = FindFirst<BackRoomCrateInteractable>();
            Assert.IsNotNull(crate, "No BackRoomCrateInteractable in City_Ashford.");
            Assert.AreEqual(0, gm.CrateBottleCount("ashford"), "The Ashford crate should start empty.");
            string promptBefore = crate.GetPromptText();
            Assert.IsFalse(promptBefore.StartsWith("Collect"),
                "An empty crate must not show a Collect prompt before production, got '" + promptBefore + "'.");

            // T-047: the crate Interact() puts Darlene to work in this city's back room (TryAssignUnderling) before collecting.
            crate.Interact();
            Assert.AreEqual("ashford", assignment.cityId,
                "BackRoomCrateInteractable.Interact() should assign Darlene to the back room of 'ashford' (T-047: TryAssignUnderling(\"darlene\", cityId)); cityId='" + assignment.cityId + "', LastError='" + crate.LastError + "'.");
            Assert.AreEqual(0, gm.BottleCount, "An empty crate Interact must not add bottles.");

            // Advance to the next day rollover (midnight): Darlene deposits 4 bottles into the Ashford crate.
            long tick = gm.State.tickIndex;
            int toRollover = (int)(24L - (tick % 24L));
            if (toRollover <= 0) toRollover = 24;
            gm.AdvanceTicks(toRollover);
            Assert.AreEqual(0L, gm.State.tickIndex % 24L, "AdvanceTicks should land on a day rollover (tick % 24 == 0), tick is " + gm.State.tickIndex + ".");
            Assert.AreEqual(4, gm.CrateBottleCount("ashford"),
                "Darlene (recruited, assigned to Ashford, player owns the Spur) should deposit 4 bottles at the day rollover; crate has " + gm.CrateBottleCount("ashford") + ".");

            string promptAfter = crate.GetPromptText();
            Assert.IsTrue(promptAfter.Contains("Collect"), "The crate prompt should offer a Collect after production, got '" + promptAfter + "'.");
            Assert.IsTrue(promptAfter.Contains("4"), "The crate prompt should mention 4 bottles, got '" + promptAfter + "'.");

            // Collect the crate into the carried inventory.
            int carriedBefore = gm.BottleCount;
            crate.Interact();
            Assert.AreEqual(4, crate.LastMoved, "crate.Interact() should move 4 bottles (LastError='" + crate.LastError + "').");
            Assert.AreEqual(carriedBefore + 4, gm.BottleCount, "The 4 collected bottles should be in the carried inventory.");
            Assert.AreEqual(0, gm.CrateBottleCount("ashford"), "The crate should be empty after collecting.");
            Assert.AreEqual(4, gm.BottleCountOf("bourbon", 1.0f, new string[0]), "Darlene's bottles are plain 'bourbon' at standard quality 1.0 (no ingredients).");

            // A second press on the now-empty crate moves nothing and reports an error.
            crate.Interact();
            Assert.AreEqual(0, crate.LastMoved, "An empty crate must move nothing on the second Interact().");
            Assert.IsNotNull(crate.LastError, "LastError should be non-null.");
            Assert.IsTrue(crate.LastError.Length > 0, "An empty crate Interact() should set LastError.");
        }

        // ------------------------------------------------------------------ 3 · sale: customer buys a carried bottle

        [UnityTest]
        public IEnumerator CoreLoop_Sale_CustomerBuys()
        {
            Assert.IsTrue(Application.CanStreamedLevelBeLoaded(SceneName), "Scene '" + SceneName + "' is not in Build Settings.");
            SceneManager.LoadScene(SceneName, LoadSceneMode.Single);
            for (int i = 0; i < 5; i++) yield return null;
            // Main menu = Layer 2 (Meta): while the Title is up the screen stack holds Time.timeScale at 0 and the world is
            // frozen. Dismiss it to enter gameplay (the pour / station updates advance on scaled time).
            TitleScreenUI title = FindFirst<TitleScreenUI>();
            if (title != null && title.IsVisible) title.Dismiss();
            yield return null;

            CoreTickDriver driver = FindFirst<CoreTickDriver>();
            Assert.IsNotNull(driver, "No CoreTickDriver in City_Ashford.");
            driver.enabled = false;

            GameManager gm = GameManager.Instance;
            Assert.IsNotNull(gm, "GameManager.Instance is null.");
            gm.NewGame();
            Assert.AreEqual(7L, gm.State.tickIndex, "NewGame should start at tick 7 (Day 1, 07:00, day phase).");

            SalePoint salePoint = FindFirst<SalePoint>();
            SaleCounterInteractable saleCounter = FindFirst<SaleCounterInteractable>();
            CustomerSpawner spawner = FindFirst<CustomerSpawner>();
            Assert.IsNotNull(salePoint, "No SalePoint in City_Ashford.");
            Assert.IsNotNull(saleCounter, "No SaleCounterInteractable in City_Ashford.");
            Assert.IsNotNull(spawner, "No CustomerSpawner in City_Ashford.");

            // Stop the cadence so only the customer we spawn is in line (SpawnOne() still works while disabled).
            spawner.enabled = false;

            // A cheap plain bottle everyone can afford: bourbon at 0.8 quality = $14 by day (18 * 0.8 = 14.4 -> 14), $21 at night; min budget is $20 day / $26 night.
            CoreResult added = gm.AddBottle("bourbon", 0.8f);
            Assert.IsTrue(added.success, "AddBottle('bourbon', 0.8) failed: " + added.error);
            Assert.AreEqual(1, gm.BottleCount, "Expected exactly 1 carried bottle before the sale.");
            BottleStock carried = gm.Bottles[0];
            int expectedPrice = MixCalculator.EvaluateAtTick(carried.ToMixedBatch(), gm.Config, gm.Catalog, gm.State.tickIndex).price;
            Assert.AreEqual(14, expectedPrice, "A plain bourbon bottle at quality 0.8 should cost $14 by day (18 * 0.8 = 14.4 -> 14).");
            // Wave B (Hands loop): a sale in a city that favours the product pays a preferred-product tip
            // (+preferenceSaleBonusPercent, bourbon is Ashford's featured scheme) on top of the MixCalculator price.
            CityState tipCity = gm.State.FindCity(gm.State.player.currentCityId);
            int prefTipPct = tipCity != null ? RegularRules.SalePreferenceBonusPercent(tipCity, gm.Config, carried.productId) : 0;
            int expectedSalePrice = prefTipPct > 0 ? expectedPrice + (int)((long)expectedPrice * prefTipPct / 100) : expectedPrice;
            Assert.AreEqual(15, expectedSalePrice, "Bourbon in Ashford: $14 + 10% preferred-product tip = $15.");
            int dirtyBefore = gm.State.player.dirtyCash;
            int bottlesBefore = gm.BottleCount;

            CustomerBrain customer = spawner.SpawnOne();
            Assert.IsNotNull(customer, "CustomerSpawner.SpawnOne() returned null (spawn points / salePoint / body source wiring).");
            Assert.AreEqual(1, salePoint.QueueLength, "The spawned customer should be queued at the SalePoint.");
            Assert.AreEqual(0, customer.QueueIndex, "The spawned customer should be at the front of the queue.");
            Assert.IsTrue(customer.Budget >= expectedPrice, "Customer budget $" + customer.Budget + " cannot afford the $" + expectedPrice + " bottle (day budgets are $20-$90).");

            // Fast-forward the walk: warp the NavMeshAgent from the spawn point to its queue slot, then to the serve spot.
            // If the warp is refused (off NavMesh) the customer simply walks and the 25 s deadline covers it.
            Vector3 slot = salePoint.QueueSlotPosition(0, salePoint.ServePosition);
            bool warpedToSlot = false;
            bool warpedToServe = false;
            float walkDeadline = Time.realtimeSinceStartup + 25f;
            while (Time.realtimeSinceStartup < walkDeadline && !customer.ReadyToServe && customer.LastSale == null)
            {
                NavMeshAgent agent = customer.Agent;
                if (agent != null && agent.isOnNavMesh)
                {
                    if (!warpedToSlot && customer.State == NpcState.Travel)
                    {
                        warpedToSlot = true;
                        agent.Warp(slot);
                        customer.SetDestination(slot);
                    }
                    else if (!warpedToServe && customer.State == NpcState.Buy && !customer.IsAtServePoint)
                    {
                        warpedToServe = true;
                        Vector3 serve = salePoint.ServePosition;
                        agent.Warp(serve);
                        customer.SetDestination(serve);
                    }
                }
                yield return null;
            }
            Assert.IsTrue(customer.ReadyToServe || customer.LastSale != null,
                "Customer never became ReadyToServe within 25 s (state=" + customer.State + ", queueIndex=" + customer.QueueIndex + ", atServePoint=" + customer.IsAtServePoint + ", agent=" + (customer.Agent != null ? (customer.Agent.isOnNavMesh ? "on mesh" : "off mesh") : "null") + ").");

            // Serve: SalePoint.autoServe sells in Update; nudge through the sale counter's Interact() while the customer is ready.
            float serveDeadline = Time.realtimeSinceStartup + 10f;
            while (customer.LastSale == null && Time.realtimeSinceStartup < serveDeadline)
            {
                if (customer.ReadyToServe) saleCounter.Interact(); // SaleCounterInteractable -> SalePoint.ServeNext()
                yield return null;
            }

            Assert.IsNotNull(customer.LastSale,
                "The customer was not served within 10 s (SalePoint.LastStatus=" + salePoint.LastStatus + ", counter.LastStatus=" + saleCounter.LastStatus + ", counter.LastError='" + saleCounter.LastError + "').");
            Assert.IsTrue(customer.LastSale.success, "Sale failed: " + customer.LastSale.error);
            Assert.AreEqual(expectedSalePrice, customer.LastSale.price, "The sold bottle should be priced by MixCalculator for the current tick plus any preferred-product tip.");
            Assert.AreEqual(dirtyBefore + expectedSalePrice, gm.State.player.dirtyCash, "Dirty cash should increase by the bottle price ($" + expectedSalePrice + ").");
            Assert.AreEqual(bottlesBefore - 1, gm.BottleCount, "The sold bottle should have left the carried inventory.");
            Assert.AreEqual(0, gm.BottleCount, "No bottles should be carried after the only bottle was sold.");
        }
    }
}
