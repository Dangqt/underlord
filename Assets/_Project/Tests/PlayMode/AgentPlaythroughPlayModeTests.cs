using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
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
    /// "The agent plays the game": one PlayMode agent policy in the real City_Ashford scene that runs the
    /// Chapter 1 loop end to end through the real wired components and the real Core ticker:
    ///
    ///   boot (load scene, dismiss Title, freeze CoreTickDriver + WorldTicker, NewGame, advance to 08:00)
    ///   -> buy at the Hardware counter  (PlayerInteractor raycast [E] -> VendorScreenUI open on page 1
    ///      -> grid / page / bulk keys -> Enter buys base bottle + first ingredient -> HotbarHudUI +
    ///      pouch + vendor inventory panel -> Esc closes; the day-2 buy closes with E)
    ///   -> mix at the alley still      ([E] LOAD BASE -> hold pour -> [E] add the bought ingredient ->
    ///      shake -> LockShakeAt(0.5) Perfect -> [E] COLLECT)
    ///   -> serve a customer at the Rusty Spur till (real CustomerSpawner cadence + CustomerBrain
    ///      NavMesh walk + SalePoint queue + SaleCounterInteractable [E] / autoServe + GameManager.Sell)
    ///   -> repeat (buy, mix, sell) until dirty cash >= $100 or 3 sell cycles
    ///   -> sleep at the motel bed      ([E] BedInteractable -> GameManager.Sleep -> Day 2 07:00 ->
    ///      SleepSummaryUI -> Wake Up -> advance to 08:00 -> buy again).
    ///
    /// Every station step teleports the player to a documented standing anchor (docs/art/ashford-greybox.md,
    /// docs/art/scene-wiring.md), faces the object and then really relies on PlayerInteractor.Update()'s
    /// 3 m raycast + layer mask to set CurrentTarget BEFORE calling PlayerInteractor.Interact(). The aim
    /// policy first tries a level look (pitch 0), then a natural look sweep of at most +/-20 degrees; if the
    /// target is only reachable with a steeper look the test logs a UX finding (not a failure) and aims at
    /// the collider centre so the rest of the loop still runs on the real raycast.
    ///
    /// The test writes a readable transcript to docs/playtest/agent-run.md (overwritten per run; resolved
    /// from Application.dataPath/../../docs/playtest/agent-run.md) and logs every line with [agent].
    ///
    /// No Core shortcuts: money, bottles, ingredients, stock consumption, pricing and the sale all go
    /// through the real components / GameManager. Determinism: CoreTickDriver and WorldTicker are disabled
    /// (ticks are advanced by hand), MixStationInput is disabled (pour via MixStation.SetPourHeld, shake
    /// via the station's own BeginShake / LockShakeAt like CoreLoopPlayModeTests).
    /// </summary>
    public class AgentPlaythroughPlayModeTests
    {
        private const string SceneName = "City_Ashford";
        private const string SaveFileName = "save.json";

        private const int MaxSellCycles = 3;
        private const int DirtyCashGoal = 100;
        private const float TillWaitTimeoutSec = 60f;
        private const float NaturalPitchLimitDeg = 20f;
        private const float NaturalPitchStepDeg = 2f;

        // Documented standing anchors (docs/art/ashford-greybox.md section 7, docs/art/scene-wiring.md).
        // Reworked base town: row_a (Spur + alley + Hardware) +(+2,+36), motel cluster +(+58,-45).
        private static readonly Vector3 HardwareAnchor = new Vector3(48f, 0.10f, 48.1f); // 1.1 m in front of relocated HardwareCounter box z 46.1..47.0
        private static readonly Vector3 StillAnchor = new Vector3(34.2f, 0.10f, 48.0f);   // relocated Alley_Still, 0.55 m in front of the still proxy box
        private static readonly Vector3 TillAnchor = new Vector3(23.0f, 0.10f, 52.3f);   // relocated Spur_SaleCounter, 0.9 m in front of the till box z 50.6..51.4
        private static readonly Vector3 BedAnchor = new Vector3(100.4f, 0.10f, 9.6f);    // relocated motel room floor, ~2.5 m from the bed box (x 97.25..98.35)

        private sealed class SaleRecord
        {
            public SaleResult result;
            public bool viaCounterPress;
            public int cycle;
            public long tick;
        }

        // ---- scene / runtime
        private GameManager gm;
        private PlayerController player;
        private PlayerInteractor interactor;
        private CharacterController controller;
        private Camera view;
        private VendorScreenUI vendor;
        private HotbarHudUI hotbar;
        private HudController hud;
        private ShopCounterInteractable shop;
        private MixStation station;
        private SaleCounterInteractable till;
        private SalePoint salePoint;
        private CustomerSpawner spawner;
        private BedInteractable bed;

        // ---- agent state
        private string buyBaseId = "";
        private string buyIngId = "";
        private int buyBaseCost;
        private int buyIngCost;
        private int currentCycle;
        private bool inCounterCall;
        private bool verboseEvents = true;
        private int sleepEventCount;
        private int fallbackCount;
        private int fallbackSales;
        private int tillSalesViaCounterPress;
        private int tillSalesViaAutoServe;
        private string lastPromptRaised = "";

        // ---- reporting
        private readonly StringBuilder transcript = new StringBuilder();
        private readonly List<string> findings = new List<string>();
        private readonly List<SaleRecord> sales = new List<SaleRecord>();
        private readonly List<WorldEvent> worldEvents = new List<WorldEvent>();
        private int passCount;
        private string failedStep = "";
        private bool transcriptComplete;
        private bool hooked;
        private DateTime runStartedUtc;
        private float runStartedRealtime;

        [SetUp]
        public void SetUp()
        {
            string savePath = Path.Combine(Application.persistentDataPath, SaveFileName);
            if (File.Exists(savePath)) File.Delete(savePath);
        }

        [TearDown]
        public void TearDown()
        {
            Unhook();
            WriteTranscript();
            try
            {
                string savePath = Path.Combine(Application.persistentDataPath, SaveFileName);
                if (File.Exists(savePath)) File.Delete(savePath);
            }
            catch (Exception)
            {
                // best effort cleanup only
            }
        }

        // =========================================================================================
        // The test: drive the agent policy and let failures surface to the PlayMode test runner.
        // =========================================================================================

        [UnityTest]
        public IEnumerator AgentPlaythrough_Chapter1_BuyMixSellSleepRepurchase()
        {
            yield return Drive(RunAgent());
            Unhook();
            WriteTranscript();
            Log("run finished — transcript written to docs/playtest/agent-run.md");
        }

        // =========================================================================================
        // The agent policy
        // =========================================================================================

        private IEnumerator RunAgent()
        {
            runStartedUtc = DateTime.UtcNow;
            runStartedRealtime = Time.realtimeSinceStartup;

            // ---------------- 1. boot & setup
            Expect(Application.CanStreamedLevelBeLoaded(SceneName), "boot: scene '" + SceneName + "' is not in Build Settings");
            SceneManager.LoadScene(SceneName, LoadSceneMode.Single);
            for (int i = 0; i < 5; i++) yield return null;

            TitleScreenUI title = FindFirst<TitleScreenUI>();
            bool titleWasVisible = title != null && title.IsVisible;
            if (title != null && title.IsVisible) title.Dismiss();
            yield return null;
            yield return null;

            CoreTickDriver driver = FindFirst<CoreTickDriver>();
            Expect(driver != null, "boot: no CoreTickDriver in City_Ashford");
            driver.enabled = false;
            WorldTicker ticker = FindFirst<WorldTicker>();
            bool tickerFrozen = false;
            if (ticker != null)
            {
                ticker.enabled = false;
                tickerFrozen = true;
            }
            foreach (MixStationInput input in FindAll<MixStationInput>()) input.enabled = false;

            gm = GameManager.Instance;
            Expect(gm != null && gm.State != null && gm.Config != null && gm.Catalog != null,
                "boot: GameManager.Instance / State / Config / Catalog missing after loading City_Ashford");
            gm.NewGame();
            Expect(gm.State.tickIndex == 7L, "boot: NewGame should start at tick 7 (Day 1 07:00), got tick " + gm.State.tickIndex);
            Expect(gm.State.player.currentCityId == "ashford", "boot: NewGame should start in ashford, got '" + gm.State.player.currentCityId + "'");

            player = FindFirst<PlayerController>();
            Expect(player != null, "boot: no PlayerController in City_Ashford");
            controller = player.GetComponent<CharacterController>();
            Expect(controller != null, "boot: PlayerController object has no CharacterController");
            interactor = player.GetComponent<PlayerInteractor>();
            Expect(interactor != null, "boot: PlayerController object has no PlayerInteractor");
            view = player.GetComponentInChildren<Camera>(true);
            Expect(view != null, "boot: the player rig has no view Camera");
            vendor = FindFirst<VendorScreenUI>();
            Expect(vendor != null, "boot: no VendorScreenUI in City_Ashford (HUD_Canvas)");
            hotbar = FindFirst<HotbarHudUI>();
            Expect(hotbar != null, "boot: no HotbarHudUI in City_Ashford (HUD_Canvas)");
            hud = FindFirst<HudController>();
            shop = FindFirst<ShopCounterInteractable>();
            Expect(shop != null, "boot: no ShopCounterInteractable in City_Ashford");
            station = FindFirst<MixStation>();
            Expect(station != null, "boot: no MixStation in City_Ashford");
            till = FindFirst<SaleCounterInteractable>();
            Expect(till != null, "boot: no SaleCounterInteractable in City_Ashford");
            salePoint = FindFirst<SalePoint>();
            Expect(salePoint != null, "boot: no SalePoint in City_Ashford");
            spawner = FindFirst<CustomerSpawner>();
            Expect(spawner != null, "boot: no CustomerSpawner in City_Ashford");
            bed = FindFirst<BedInteractable>();
            Expect(bed != null, "boot: no BedInteractable in City_Ashford");

            Hook();
            yield return null;
            yield return null;

            Collider shopCol = shop.GetComponent<Collider>();
            int shopLayer = shopCol != null ? shopCol.gameObject.layer : 8;
            Log("boot: scene " + SceneName + " loaded; title " + (titleWasVisible ? "dismissed" : "was not visible") +
                "; CoreTickDriver disabled; WorldTicker " + (ticker != null ? "disabled" : "not present") +
                "; MixStationInput disabled; NewGame tick " + gm.State.tickIndex + " (clean $" + gm.State.player.cleanCash + ", dirty $" + gm.State.player.dirtyCash + ")");
            Log("boot: player rig '" + player.name + "', view camera '" + view.name + "' local " + Fmt(view.transform.localPosition) + ", raycast range 3 m, counter collider layer " + shopLayer + " '" + LayerMask.LayerToName(shopLayer) + "'");
            Log("boot: top screen '" + UIScreenStack.TopScreenId + "', UIScreenRules.WorldInputBlocked=" + UIScreenRules.WorldInputBlocked + ", timeScale=" + F1(Time.timeScale) + ", Time.time=" + F2(Time.time));

            Expect(!UIScreenRules.WorldInputBlocked, "boot: world input is blocked right after the title was dismissed (top screen '" + UIScreenStack.TopScreenId + "')");

            // advance to 08:00 (shops open) like the existing CoreLoop PlayMode test
            int guard = 0;
            while (!gm.IsShopOpenNow && guard++ < 6)
            {
                bool ok = gm.AdvanceTick();
                Expect(ok, "clock: GameManager.AdvanceTick() refused at tick " + gm.State.tickIndex + " (locked=" + gm.IsClockLocked + ") while advancing to the shop-open hour");
            }
            Expect(gm.IsShopOpenNow, "clock: shops are not open after advancing from 07:00 (tick " + gm.State.tickIndex + ", hour " + GameClock.HourOf(gm.State.tickIndex, gm.Config) + ")");
            Expect(gm.State.tickIndex == 8L, "clock: expected tick 8 (Day 1 08:00) after one AdvanceTick from tick 7, got " + gm.State.tickIndex);
            Log("clock: Day " + GameClock.DayOf(gm.State.tickIndex, gm.Config) + " " + Hour2(GameClock.HourOf(gm.State.tickIndex, gm.Config)) + " (tick " + gm.State.tickIndex + ", IsShopOpenNow=" + gm.IsShopOpenNow + ")");
            Log("state: " + StateLine());

            // ---------------- 2. the loop: buy -> mix -> sell, repeated
            int completedCycles = 0;
            while (completedCycles < MaxSellCycles && gm.State.player.dirtyCash < DirtyCashGoal)
            {
                int cycle = completedCycles + 1;
                if (cycle > 1)
                {
                    bool adv = gm.AdvanceTick();
                    Expect(adv, "clock: AdvanceTick refused before cycle " + cycle + " (tick " + gm.State.tickIndex + ", hour " + GameClock.HourOf(gm.State.tickIndex, gm.Config) + ")");
                    Expect(gm.IsShopOpenNow, "clock: shops closed before cycle " + cycle + " (tick " + gm.State.tickIndex + ", hour " + GameClock.HourOf(gm.State.tickIndex, gm.Config) + ")");
                    Log("clock: Day " + GameClock.DayOf(gm.State.tickIndex, gm.Config) + " " + Hour2(GameClock.HourOf(gm.State.tickIndex, gm.Config)) + " (tick " + gm.State.tickIndex + ", IsShopOpenNow=" + gm.IsShopOpenNow + ")");
                }
                yield return Drive(RunCycle(cycle));
                completedCycles++;
            }
            Pass("loop: " + completedCycles + " completed sell cycle(s) at " + Clock() +
                " → dirty $" + gm.State.player.dirtyCash + " (goal $" + DirtyCashGoal + " or " + MaxSellCycles + " cycles), clean $" + gm.State.player.cleanCash +
                ", till sales via counter [E] press " + tillSalesViaCounterPress + " / via autoServe " + tillSalesViaAutoServe + " / fallback " + fallbackSales);
            Log("state: " + StateLine());

            // ---------------- 3. sleep & next day
            Log("## Sleep & next day");
            yield return Drive(SleepAtBedAndStartDayTwo());

            // one more buy to prove the next-day loop works
            int day2WalletBefore = Wallet();
            int day2BottlesBefore = gm.BottleCount;
            yield return Drive(BuyAtHardwareCounter(false));
            Expect(gm.BottleCount == day2BottlesBefore + 1, "day 2 buy: bottle count " + gm.BottleCount + " != " + (day2BottlesBefore + 1));
            Expect(Wallet() == day2WalletBefore - buyBaseCost, "day 2 buy: wallet $" + Wallet() + " != $" + day2WalletBefore + " - $" + buyBaseCost);
            Pass("day 2 buy " + buyBaseId + " $" + buyBaseCost + " → clean $" + gm.State.player.cleanCash + ", dirty $" + gm.State.player.dirtyCash + ", bottles " + gm.BottleCount +
                ", day " + GameClock.DayOf(gm.State.tickIndex, gm.Config) + " " + Hour2(GameClock.HourOf(gm.State.tickIndex, gm.Config)));
            Log("state: " + StateLine());

            // global notes that are findings, not failures
            findings.Add("Sale WorldEvent: Core's GameManager.Sell() does not write a WorldEvent — WorldEventTypes has no 'sale' type; the only WorldEvents that fired during this run are listed in the transcript. A sale is evidenced by SalePoint.Sold, dirty cash and the DailyLedger (salesUnits / salesDirty), which the test asserts.");
            if (fallbackCount == 0) findings.Add("Customers: every sale came from a real CustomerSpawner-spawned customer walking the baked NavMesh (no SpawnOne/Warp fallback was needed).");
            else findings.Add("Customers: " + fallbackCount + " cycle(s) needed the SpawnOne + NavMeshAgent.Warp fallback (simulated shortcut, see transcript).");

            transcriptComplete = true;
            Pass("Chapter 1 agent playthrough complete: buy → mix → sell ×" + completedCycles + " → sleep → Day 2 buy");
        }

        // ------------------------------------------------------------------ one cycle: buy, mix, sell

        private IEnumerator RunCycle(int cycle)
        {
            currentCycle = cycle;
            Log("## Cycle " + cycle + " — " + Clock());
            int wallet0 = Wallet();
            int clean0 = gm.State.player.cleanCash;
            int dirty0 = gm.State.player.dirtyCash;
            int bottles0 = gm.BottleCount;
            int sales0 = sales.Count;
            int ledgerUnits0 = gm.Ledger.salesUnits;
            int ledgerDirty0 = gm.Ledger.salesDirty;
            int xp0 = gm.State.player.xp;
            int events0 = worldEvents.Count;
            Log("cycle " + cycle + " start: clean $" + clean0 + ", dirty $" + dirty0 + ", bottles " + bottles0 + ", ingredients " + gm.IngredientTotal + ", xp " + xp0 + ", ledger salesUnits " + ledgerUnits0 + " / salesDirty $" + ledgerDirty0);

            // a. buy base bottle + first ingredient through the real vendor UI
            yield return Drive(BuyAtHardwareCounter(true));
            int totalCost = buyBaseCost + buyIngCost;

            // b. mix at the alley still
            yield return Drive(MixAtStill());

            // c. serve a customer at the Rusty Spur till
            yield return Drive(ServeAtTill(cycle));

            // ---- cycle accounting (hard asserts, no Core shortcuts)
            int salesCount = sales.Count - sales0;
            int paidSum = 0;
            int xpSum = 0;
            for (int i = sales0; i < sales.Count; i++)
            {
                paidSum += sales[i].result.paid;
                xpSum += sales[i].result.xpAwarded;
            }
            int wallet = Wallet();
            Expect(salesCount >= 1, "cycle " + cycle + ": expected at least one completed sale, observed " + salesCount);
            Expect(wallet == wallet0 - totalCost + paidSum, "cycle " + cycle + ": wallet $" + wallet + " != start $" + wallet0 + " - purchases $" + totalCost + " + sales paid $" + paidSum);
            Expect(gm.BottleCount == bottles0 + 2 - salesCount, "cycle " + cycle + ": carried bottles " + gm.BottleCount + " != start " + bottles0 + " + 2 made (base bought + mixed) - " + salesCount + " sold");
            Expect(gm.Ledger.salesUnits - ledgerUnits0 == salesCount, "cycle " + cycle + ": DailyLedger.salesUnits delta " + (gm.Ledger.salesUnits - ledgerUnits0) + " != sales " + salesCount);
            Expect(gm.Ledger.salesDirty - ledgerDirty0 == paidSum, "cycle " + cycle + ": DailyLedger.salesDirty delta $" + (gm.Ledger.salesDirty - ledgerDirty0) + " != paid $" + paidSum);
            int xpDelta = gm.State.player.xp - xp0;
            Expect(xpDelta == xpSum, "cycle " + cycle + ": xp delta " + xpDelta + " != xpAwarded sum " + xpSum + " (sales " + salesCount + ")");

            int newEvents = worldEvents.Count - events0;
            Pass("cycle " + cycle + " end: sales " + salesCount + " (+$" + paidSum + " dirty, xp +" + xpDelta + ") → clean $" + gm.State.player.cleanCash + ", dirty $" + gm.State.player.dirtyCash + ", bottles " + gm.BottleCount +
                ", ingredients " + gm.IngredientTotal + ", ledger salesUnits " + gm.Ledger.salesUnits + " / salesDirty $" + gm.Ledger.salesDirty + ", world events during cycle " + newEvents);
            if (newEvents == 0)
            {
                Log("  note: no WorldEvent was logged during cycle " + cycle + " (Core logs no sale WorldEvent; the sale is in the DailyLedger)");
            }
        }

        // ------------------------------------------------------------------ a. buy at the hardware counter

        private IEnumerator BuyAtHardwareCounter(bool buyIngredient)
        {
            string step = buyIngredient ? "buy" : "day 2 buy";
            Log("-- " + step + " @ " + Clock());

            // walk up to the counter anchor, face the object, let the real interactor raycast find it
            yield return Drive(PlacePlayer(HardwareAnchor, "hardware counter"));
            yield return Drive(AimAtInteractable("hardware counter", shop, NaturalPitchLimitDeg));
            Expect(ReferenceEquals(interactor.CurrentTarget, shop), step + ": PlayerInteractor.CurrentTarget is '" + NameOf(interactor.CurrentTarget) + "', expected ShopCounterInteractable (prompt '" + interactor.CurrentPrompt + "')");

            Expect(!vendor.IsOpen, step + ": VendorScreenUI should be closed before pressing E");
            Expect(!UIScreenRules.WorldInputBlocked, step + ": world input is blocked before pressing E (top screen '" + UIScreenStack.TopScreenId + "')");

            interactor.Interact(); // real [E] press: PlayerInteractor -> ShopCounterInteractable.Interact -> VendorScreenUI.OpenForCounter
            yield return null;
            Expect(vendor.IsOpen, step + ": interactor.Interact() on the hardware counter did not open VendorScreenUI (shop.LastError='" + shop.LastError + "', UIScreenRules.WorldInputBlocked=" + UIScreenRules.WorldInputBlocked + ", top '" + UIScreenStack.TopScreenId + "')");
            Expect(vendor.PageIndex == 0 && vendor.SelectedIndex == 0, step + ": vendor should open on page 1 with offer 0 selected (page " + (vendor.PageIndex + 1) + ", sel " + vendor.SelectedIndex + ")");
            Expect(vendor.OfferCount == shop.OfferCount && vendor.OfferCount >= 2, step + ": vendor offers " + vendor.OfferCount + " != counter offers " + shop.OfferCount + " (expected base bottle + ingredients)");
            Pass(step + " E at counter opens VendorScreenUI \"" + vendor.TitleText + "\" on page " + (vendor.PageIndex + 1) + "/" + vendor.PageCount + " (" + vendor.PageLabel + ", " + vendor.OfferCount + " offers, sel 0, wallet \"" + vendor.WalletText + "\", kind " + vendor.VendorKind + ")");

            // --- base bottle: Enter buys the selected offer (bulk x1)
            ShopCounterInteractable.VendorOffer baseOffer = shop.GetOffer(0);
            Expect(!baseOffer.isIngredient && baseOffer.id == "bourbon", step + ": offer 0 should be the base bottle (bourbon), got '" + baseOffer.id + "' ingredient=" + baseOffer.isIngredient);
            int walletBefore = Wallet();
            int bottlesBefore = gm.BottleCount;
            bool enterBase = vendor.HandleKey(KeyCode.Return);
            Expect(enterBase && !vendor.FeedbackIsError && vendor.Feedback.StartsWith("Bought 1"), step + ": Enter/BuySelected on the base bottle failed: feedback '" + vendor.Feedback + "' error=" + vendor.FeedbackIsError + " shop.LastError='" + shop.LastError + "'");
            Expect(gm.BottleCount == bottlesBefore + 1, step + ": bottle count " + gm.BottleCount + " != " + (bottlesBefore + 1) + " after buying the base bottle");
            Expect(Wallet() == walletBefore - baseOffer.cost, step + ": wallet $" + Wallet() + " != $" + walletBefore + " - $" + baseOffer.cost);
            Expect(shop.LastError == "" && shop.LastPricePaid == baseOffer.cost, step + ": shop.LastError='" + shop.LastError + "' shop.LastPricePaid=" + shop.LastPricePaid + " (expected $" + baseOffer.cost + ")");
            yield return null;
            yield return null;
            Expect(hotbar.IsVisible, step + ": HotbarHudUI is not visible after buying the base bottle");
            Expect(hotbar.CellHasIcon(0) && hotbar.CellIconId(0) == baseOffer.id, step + ": hotbar cell 0 icon '" + hotbar.CellIconId(0) + "' CellHasIcon=" + hotbar.CellHasIcon(0) + " (expected '" + baseOffer.id + "')");
            Expect(hotbar.Slots != null && hotbar.Slots.Count > 0 && !hotbar.Slots[0].Empty && hotbar.Slots[0].ProductId == baseOffer.id, step + ": hotbar slot 0 view-model should hold '" + baseOffer.id + "'");
            Expect(vendor.InventoryText.Contains(baseOffer.name + " \u00B7 Q100 \u00B7 Plain \u00B7 \u00D7"), step + ": vendor inventory panel should list the real stack row \"" + baseOffer.name + " · Q100 · Plain · ×N\", got \"" + OneLine(vendor.InventoryText) + "\"");
            Pass("buy " + baseOffer.id + " $" + baseOffer.cost + " (" + baseOffer.name + ") → clean $" + gm.State.player.cleanCash + ", dirty $" + gm.State.player.dirtyCash + ", bottles " + gm.BottleCount +
                " · feedback \"" + vendor.Feedback + "\" · hotbar[0] icon '" + hotbar.CellIconId(0) + "' · vendor inventory \"" + OneLine(vendor.InventoryText) + "\"");
            buyBaseId = baseOffer.id;
            buyBaseCost = baseOffer.cost;

            // --- ingredient: page keys, 2D grid keys, bulk keys, Enter buys offer 1
            if (buyIngredient)
            {
                Expect(!hotbar.PouchVisible, step + ": pouch should still be hidden before any ingredient is carried (PouchVisible=" + hotbar.PouchVisible + ")");

                if (vendor.PageCount > 1)
                {
                    // VendorScreenUI key map (as shipped): Q/PageUp previous page, Tab/PageDown next page, Esc/E close.
                    bool keyTab = vendor.HandleKey(KeyCode.Tab);
                    Expect(keyTab && vendor.PageIndex == 1 && vendor.SelectedIndex == vendor.FirstVisible, step + ": Tab should page to page 2 with its first offer selected (page " + (vendor.PageIndex + 1) + ", sel " + vendor.SelectedIndex + ", firstVisible " + vendor.FirstVisible + ")");
                    Pass("page key Tab → page " + (vendor.PageIndex + 1) + "/" + vendor.PageCount + " (\"" + vendor.PageLabel + "\", sel " + vendor.SelectedIndex + ")");
                    bool keyQ = vendor.HandleKey(KeyCode.Q);
                    Expect(keyQ && vendor.PageIndex == 0 && vendor.SelectedIndex == 0, step + ": Q should return to page 1 with offer 0 selected (page " + (vendor.PageIndex + 1) + ", sel " + vendor.SelectedIndex + ")");
                    Pass("page key Q → page " + (vendor.PageIndex + 1) + "/" + vendor.PageCount + " (\"" + vendor.PageLabel + "\", sel 0)");
                }
                else
                {
                    Log("  note: vendor has a single page (" + vendor.PageCount + "); Q/Tab page keys are no-ops here");
                }

                bool keyD = vendor.HandleKey(KeyCode.D);
                Expect(keyD && vendor.SelectedIndex == 1 && vendor.SelectedCellSlot() == 1, step + ": D should move the 2D grid selection to offer 1 (selected " + vendor.SelectedIndex + ", slot " + vendor.SelectedCellSlot() + ")");
                int afterD = vendor.SelectedIndex;
                int afterS = afterD;
                if (vendor.OfferCount > 6)
                {
                    vendor.HandleKey(KeyCode.S);
                    afterS = vendor.SelectedIndex;
                    Expect(afterS > afterD && afterS < vendor.OfferCount, step + ": S should move down one grid row (selected " + afterS + ")");
                    vendor.HandleKey(KeyCode.W);
                    Expect(vendor.SelectedIndex == afterD, step + ": W should move back up to offer " + afterD + " (selected " + vendor.SelectedIndex + ")");
                }
                Pass("grid keys: D → offer " + afterD + (afterS != afterD ? ", S → offer " + afterS + ", W → offer " + vendor.SelectedIndex : "") + " (slot " + vendor.SelectedCellSlot() + ", row \"" + vendor.SelectedRowLine + "\")");

                vendor.HandleKey(KeyCode.X);
                Expect(vendor.BulkCount == 5, step + ": X should cycle bulk ×1 → ×5 (got ×" + vendor.BulkCount + ")");
                vendor.HandleKey(KeyCode.Z);
                Expect(vendor.BulkCount == 1, step + ": Z should cycle bulk back to ×1 (got ×" + vendor.BulkCount + ")");
                Pass("bulk keys: X → ×5, Z → ×1 (BulkIndex " + vendor.BulkIndex + ")");

                ShopCounterInteractable.VendorOffer ingOffer = shop.GetOffer(1);
                Expect(ingOffer.isIngredient, step + ": offer 1 should be an ingredient, got '" + ingOffer.id + "'");
                IngredientData ingData = gm.Catalog.FindIngredient(ingOffer.id);
                Expect(ingData != null, step + ": offer '" + ingOffer.id + "' is not in catalog.ingredients");
                int ingBefore = gm.GetIngredientCount(ingOffer.id);
                int walletBeforeIng = Wallet();
                int bottlesBeforeIng = gm.BottleCount;
                bool enterIng = vendor.HandleKey(KeyCode.Return);
                Expect(enterIng && !vendor.FeedbackIsError && vendor.Feedback.StartsWith("Bought 1"), step + ": Enter on ingredient '" + ingOffer.id + "' failed: feedback '" + vendor.Feedback + "' error=" + vendor.FeedbackIsError + " shop.LastError='" + shop.LastError + "'");
                Expect(gm.GetIngredientCount(ingOffer.id) == ingBefore + 1, step + ": ingredient '" + ingOffer.id + "' count " + gm.GetIngredientCount(ingOffer.id) + " != " + (ingBefore + 1));
                Expect(gm.BottleCount == bottlesBeforeIng, step + ": buying an ingredient must not change the bottle count (" + gm.BottleCount + " != " + bottlesBeforeIng + ")");
                Expect(Wallet() == walletBeforeIng - ingOffer.cost, step + ": wallet $" + Wallet() + " != $" + walletBeforeIng + " - $" + ingOffer.cost);
                yield return null;
                yield return null;
                Expect(hotbar.PouchVisible, step + ": HotbarHudUI.PouchVisible is false after buying ingredient '" + ingOffer.id + "'");
                PouchChip chip = FindChip(hotbar.Pouch, ingOffer.id);
                Expect(chip != null, step + ": hotbar pouch chips do not contain '" + ingOffer.id + "' (" + ChipList(hotbar.Pouch) + ")");
                Expect(chip.CountText == "\u00D7" + (ingBefore + 1), step + ": pouch chip count '" + chip.CountText + "' != ×" + (ingBefore + 1));
                Expect(vendor.InventoryText.Contains(ingOffer.name + " \u00D7" + (ingBefore + 1)), step + ": vendor inventory panel missing \"" + ingOffer.name + " ×" + (ingBefore + 1) + "\": \"" + OneLine(vendor.InventoryText) + "\"");
                Pass("buy " + ingOffer.id + " $" + ingOffer.cost + " (" + ingOffer.name + ") → clean $" + gm.State.player.cleanCash + ", dirty $" + gm.State.player.dirtyCash + ", bottles " + gm.BottleCount + ", pouch chip \"" + chip.Name + " " + chip.CountText + "\" (" + ChipList(hotbar.Pouch) + ") · feedback \"" + vendor.Feedback + "\"");
                buyIngId = ingOffer.id;
                buyIngCost = ingOffer.cost;
            }

            // --- close the vendor screen and hand the world back: Esc on the full buy cycles, E on the day-2 buy
            //     (the shipped key map / hint says "[Esc/E] close" - the store is entered with E, so E closes it again)
            KeyCode closeKey = buyIngredient ? KeyCode.Escape : KeyCode.E;
            bool keyClose = vendor.HandleKey(closeKey);
            if (!buyIngredient && vendor.IsOpen)
            {
                // The shipped key map closes with Esc/E; if a build maps E to something else, fall back to Esc like a player would.
                closeKey = KeyCode.Escape;
                keyClose = vendor.HandleKey(closeKey);
            }
            Expect(keyClose && !vendor.IsOpen, step + ": Esc/E should close the vendor screen (IsOpen=" + vendor.IsOpen + ")");
            yield return null;
            yield return null;
            Expect(!UIScreenRules.WorldInputBlocked, step + ": world input still blocked after closing the vendor screen (top '" + UIScreenStack.TopScreenId + "')");
            Pass(closeKey + " closes the vendor screen; world input unblocked (top '" + UIScreenStack.TopScreenId + "')");
        }

        // ------------------------------------------------------------------ b. mix at the alley still

        private IEnumerator MixAtStill()
        {
            Log("-- mix @ " + Clock());
            yield return Drive(PlacePlayer(StillAnchor, "alley still"));
            yield return Drive(AimAtInteractable("alley still", station, NaturalPitchLimitDeg));
            Expect(ReferenceEquals(interactor.CurrentTarget, station), "mix: PlayerInteractor.CurrentTarget is '" + NameOf(interactor.CurrentTarget) + "', expected MixStation (prompt '" + interactor.CurrentPrompt + "')");
            Expect(station.State == MixStationState.Empty, "mix: station should start Empty, is " + station.State);
            Expect(!UIScreenRules.WorldInputBlocked, "mix: world input is blocked at the still (top '" + UIScreenStack.TopScreenId + "')");

            // E: LOAD BASE
            Expect(interactor.CurrentPrompt == "LOAD BASE", "mix: prompt at the Empty station should be 'LOAD BASE', got '" + interactor.CurrentPrompt + "'");
            interactor.Interact();
            Expect(station.State == MixStationState.BaseLoaded, "mix: E (LOAD BASE) did not load the base: state " + station.State + ", LastError '" + station.LastError + "'");
            Expect(station.ProductId == buyBaseId, "mix: station loaded '" + station.ProductId + "', expected the bought base '" + buyBaseId + "'");
            Expect(station.Prompt == MixPrompt.Pour, "mix: after loading the base the minigame prompt should be Pour, is " + station.Prompt);
            Pass("E loads base '" + station.ProductId + "' → " + station.State + " (prompt " + station.Prompt + ", station prompt text \"" + station.GetPromptText() + "\")");

            // hold the pour (the Pour action's hook: MixStation.SetPourHeld(true)) until the glass is full
            float pourStart = Time.realtimeSinceStartup;
            station.SetPourHeld(true);
            float pourDeadline = pourStart + 10f;
            while (station.State == MixStationState.BaseLoaded && Time.realtimeSinceStartup < pourDeadline) yield return null;
            station.SetPourHeld(false);
            float pourSecs = Time.realtimeSinceStartup - pourStart;
            Expect(station.State == MixStationState.Adding, "mix: holding the pour for " + F2(pourSecs) + " s did not fill the base glass (state " + station.State + ", fill " + F2(station.PourFill01) + ", LastError '" + station.LastError + "')");
            Pass("pour held " + F2(pourSecs) + " s (SetPourHeld) → base glass full → Adding (prompt " + station.Prompt + ", next stocked ingredient '" + station.NextIngredientId + "')");

            // E: adds the next stocked cycle ingredient — the one bought at the counter (offer 1)
            Expect(station.Prompt == MixPrompt.Pour, "mix: with a stocked ingredient the prompt should be Pour, is " + station.Prompt);
            Expect(station.NextIngredientId == buyIngId, "mix: the station's next stocked cycle ingredient is '" + station.NextIngredientId + "', but the agent bought '" + buyIngId + "' (offer 1)");
            int stockBefore = gm.GetIngredientCount(buyIngId);
            Expect(stockBefore >= 1, "mix: expected at least 1 × '" + buyIngId + "' in Core stock before adding it, have " + stockBefore);
            Expect(ReferenceEquals(interactor.CurrentTarget, station), "mix: the ray lost the MixStation before pressing E to add the ingredient (target '" + NameOf(interactor.CurrentTarget) + "')");
            interactor.Interact();
            Expect(station.State == MixStationState.Adding && station.IngredientCount == 1 && station.IngredientIds[0] == buyIngId,
                "mix: E (add ingredient '" + buyIngId + "') failed: state " + station.State + ", ingredients [" + Join(station.IngredientIds) + "], LastError '" + station.LastError + "'");
            Expect(gm.GetIngredientCount(buyIngId) == stockBefore - 1, "mix: Core stock of '" + buyIngId + "' is " + gm.GetIngredientCount(buyIngId) + ", expected " + (stockBefore - 1));
            Expect(station.Prompt == MixPrompt.Shake, "mix: with no stocked ingredient left the prompt should be Shake, is " + station.Prompt);
            yield return null;
            yield return null;
            Expect(!hotbar.PouchVisible, "mix: the HUD pouch should hide after the last ingredient was consumed (PouchVisible=" + hotbar.PouchVisible + ", chips " + ChipList(hotbar.Pouch) + ")");
            Pass("E adds ingredient '" + buyIngId + "' (stock " + stockBefore + " → " + gm.GetIngredientCount(buyIngId) + ", glass [" + Join(station.IngredientIds) + "], prompt " + station.Prompt + ", pouch now hidden)");

            // shake: the Shake press with the Shake prompt begins the needle; lock a Perfect marker at 0.50
            Expect(station.BeginShake(), "mix: BeginShake failed: " + station.LastError);
            Expect(station.State == MixStationState.Shaking, "mix: station should be Shaking after BeginShake, is " + station.State);
            yield return null;
            Expect(station.LockShakeAt(0.5f), "mix: LockShakeAt(0.5) failed: " + station.LastError);
            Expect(station.State == MixStationState.Ready, "mix: station should be Ready after LockShakeAt, is " + station.State + " (LastError '" + station.LastError + "')");
            Expect(station.ShakeResult == ShakeStamp.Perfect, "mix: marker 0.50 should stamp Perfect, got " + station.ShakeResult);
            Expect(Mathf.Abs(station.LockedQuality - 1.2f) < 1e-4f, "mix: Perfect shake should lock quality 1.2, got " + F2(station.LockedQuality));
            MixedBatch ready = station.ReadyBatch;
            Expect(ready != null && ready.productId == buyBaseId && Contains(ready.ingredientIds, buyIngId), "mix: ReadyBatch should be '" + buyBaseId + "' with ingredient '" + buyIngId + "', got " + (ready == null ? "null" : ready.productId + "[" + Join(ready.ingredientIds) + "]"));
            int calcPrice = MixCalculator.EvaluateAtTick(ready, gm.Config, gm.Catalog, gm.State.tickIndex).price;
            Expect(calcPrice > 0 && station.EvaluatedPrice == calcPrice, "mix: station.EvaluatedPrice " + station.EvaluatedPrice + " != MixCalculator price " + calcPrice);
            Pass("shake: BeginShake, locked at marker 0.50 → " + station.ShakeResult + " Q" + F2(station.LockedQuality) + " → Ready (batch " + ready.productId + "[" + Join(ready.ingredientIds) + "], MixCalculator price $" + calcPrice + ")");

            // E: COLLECT into the carried Core inventory
            Expect(station.GetPromptText() == "COLLECT", "mix: Ready station prompt text should be 'COLLECT', got '" + station.GetPromptText() + "'");
            Expect(ReferenceEquals(interactor.CurrentTarget, station), "mix: the ray lost the MixStation before pressing E to collect (target '" + NameOf(interactor.CurrentTarget) + "')");
            int bottlesBefore = gm.BottleCount;
            interactor.Interact();
            Expect(station.State == MixStationState.Empty, "mix: E (COLLECT) did not empty the station: state " + station.State + ", LastError '" + station.LastError + "'");
            Expect(gm.BottleCount == bottlesBefore + 1, "mix: bottle count " + gm.BottleCount + " != " + (bottlesBefore + 1) + " after collecting the mixed bottle");
            int mixedCount = gm.BottleCountOf(buyBaseId, 1.2f, new[] { buyIngId });
            Expect(mixedCount >= 1, "mix: carried inventory holds no bottle '" + buyBaseId + "' Q1.20 with ingredient '" + buyIngId + "' (BottleCountOf=" + mixedCount + ")");
            yield return null;
            yield return null;
            Pass("E collects the mixed bottle → Empty; carried " + gm.BottleCount + " bottles (mixed " + buyBaseId + "+" + buyIngId + " Q1.20 ×" + mixedCount + ")");
        }

        // ------------------------------------------------------------------ c. serve a customer at the till

        private IEnumerator ServeAtTill(int cycle)
        {
            Log("-- sell @ " + Clock());
            yield return Drive(PlacePlayer(TillAnchor, "Rusty Spur till"));
            yield return Drive(AimAtInteractable("Rusty Spur till", till, NaturalPitchLimitDeg));
            Expect(ReferenceEquals(interactor.CurrentTarget, till), "sell: PlayerInteractor.CurrentTarget is '" + NameOf(interactor.CurrentTarget) + "', expected SaleCounterInteractable (prompt '" + interactor.CurrentPrompt + "')");
            Expect(!UIScreenRules.WorldInputBlocked, "sell: world input is blocked at the till (top '" + UIScreenStack.TopScreenId + "')");
            Expect(gm.BottleCount > 0, "sell: no carried bottle to sell at the till (BottleCount=0)");
            Expect(interactor.CurrentPrompt.StartsWith("Stock bottle for sale"), "sell: till prompt '" + interactor.CurrentPrompt + "' should offer the front bottle for sale");
            Log("  till ready: prompt \"" + interactor.CurrentPrompt + "\" · spawner enabled=" + spawner.enabled + " active=" + spawner.ActiveCount + " pooled=" + spawner.PooledCount + " sequence=" + spawner.SpawnSequence + " · queue=" + salePoint.QueueLength + " · autoServe=" + salePoint.AutoServe);

            // Shipped wiring: SalePoint.AutoServe is left exactly as the scene serializes it (true). The agent still tries the
            // real counter [E] press whenever it sees a ready customer; whether autoServe or the press settles the sale is logged.
            // Customers walk through the anchor itself (queue slot 0 at (21.0, 17.0) -> serve point (21.0, 15.6) is the line x=21.0
            // through the anchor (21.0, 16.3)); if a customer shoves the player off the anchor the policy steps to the till's east
            // end (21.7, 16.3, outside the lane) and re-aims, exactly like a player who just got body-checked at the bar.
            Vector3 tillAnchorPos = player.transform.position;
            Vector3 tillSideAnchor = new Vector3(21.7f, 0.10f, 16.3f);
            int relocations = 0;
            bool shoveLogged = false;

            int salesAtTill = sales.Count;
            float waitStart = Time.realtimeSinceStartup;
            float deadline = waitStart + TillWaitTimeoutSec;
            bool pressedCounter = false;
            bool loggedPressRefusal = false;
            bool loggedReadySeen = false;
            HashSet<CustomerBrain> declinedSeen = new HashSet<CustomerBrain>();
            while (sales.Count == salesAtTill)
            {
                Vector3 drift = player.transform.position - tillAnchorPos;
                drift.y = 0f;
                if (drift.magnitude > 0.35f && relocations < 6)
                {
                    relocations++;
                    if (!shoveLogged)
                    {
                        shoveLogged = true;
                        string msg = "a customer walking to the SalePoint serve point shoved the player's CharacterController " + F2(drift.magnitude) + " m off the till anchor (" + Fmt(tillAnchorPos) + " → " + Fmt(player.transform.position) +
                                     "); the PlayerInteractor ray lost the till (target '" + NameOf(interactor.CurrentTarget) + "'). Standing at the documented Spur_SaleCounter spot (21.0, 16.3) while a customer is served is not stable — the queue slot 0 (21.0, 17.0) → serve point (21.0, 15.6) lane runs straight through the player. The agent relocated to the till's east end (21.7, 16.3) to keep serving.";
                        findings.Add("REAL BUG: " + msg + " (repeats every cycle — each shove is logged in the transcript above)");
                        Log("  REAL BUG / UX FINDING " + msg);
                    }
                    else
                    {
                        Log("  REAL BUG again (cycle " + cycle + "): customer shoved the player " + F2(drift.magnitude) + " m (" + Fmt(tillAnchorPos) + " → " + Fmt(player.transform.position) + "), ray lost the till; stepping back to " + Fmt(tillSideAnchor) + " and re-aiming");
                    }
                    yield return Drive(PlacePlayer(tillSideAnchor, "Rusty Spur till east end"));
                    yield return Drive(AimAtInteractable("Rusty Spur till (east end)", till, NaturalPitchLimitDeg));
                    Expect(ReferenceEquals(interactor.CurrentTarget, till), "sell: the ray lost the SaleCounter again at the till's east end after a shove (target '" + NameOf(interactor.CurrentTarget) + "')");
                    tillAnchorPos = player.transform.position;
                    continue;
                }
                CustomerBrain front = salePoint.FrontCustomer;
                if (front != null)
                {
                    if (front.LastDeclinedPrice >= 0 && declinedSeen.Add(front))
                        Log("  customer declined: price $" + front.LastDeclinedPrice + " > budget $" + front.Budget + " (walks off, bottle returns to the carried inventory)");
                    if (front.ReadyToServe && !loggedReadySeen)
                    {
                        loggedReadySeen = true;
                        Log("  front customer ReadyToServe: budget $" + front.Budget + " pos " + Fmt(front.transform.position) + " · interactor target '" + NameOf(interactor.CurrentTarget) + "' prompt '" + interactor.CurrentPrompt + "' · worldInputBlocked=" + UIScreenRules.WorldInputBlocked + " top '" + UIScreenStack.TopScreenId + "' minigame=" + MinigameDirector.IsActive + " timeScale=" + F2(Time.timeScale) + " player " + Fmt(player.transform.position) + " cam fwd " + Fmt(view.transform.forward));
                    }
                    if (front.ReadyToServe && ReferenceEquals(interactor.CurrentTarget, till))
                    {
                        pressedCounter = true;
                        int dirtyBeforePress = gm.State.player.dirtyCash;
                        int salesBeforePress = sales.Count;
                        inCounterCall = true;
                        interactor.Interact(); // real [E] press: SaleCounterInteractable.Interact -> SalePoint.ServeNext -> GameManager.Sell
                        inCounterCall = false;
                        if (sales.Count > salesBeforePress)
                        {
                            SaleRecord rec = sales[sales.Count - 1];
                            Expect(gm.State.player.dirtyCash - dirtyBeforePress == rec.result.paid, "sell: dirty cash delta from the counter press " + (gm.State.player.dirtyCash - dirtyBeforePress) + " != sale.paid " + rec.result.paid);
                            break;
                        }
                        if (!loggedPressRefusal && till.LastError.Length > 0)
                        {
                            loggedPressRefusal = true;
                            Log("  counter press did not sell: LastStatus=" + till.LastStatus + " LastError='" + till.LastError + "'");
                        }
                    }
                }
                if (Time.realtimeSinceStartup >= deadline) break;
                yield return null;
            }

            float waited = Time.realtimeSinceStartup - waitStart;
            bool fallbackUsed = false;
            if (sales.Count == salesAtTill)
            {
                string diag = "active=" + spawner.ActiveCount + " pooled=" + spawner.PooledCount + " sequence=" + spawner.SpawnSequence + " accumulator=" + F1(spawner.Accumulator) +
                              " queue=" + salePoint.QueueLength + " lastStatus=" + salePoint.LastStatus + " pressedCounter=" + pressedCounter +
                              " target='" + NameOf(interactor.CurrentTarget) + "' prompt '" + interactor.CurrentPrompt + "' worldInputBlocked=" + UIScreenRules.WorldInputBlocked + " top '" + UIScreenStack.TopScreenId + "' minigame=" + MinigameDirector.IsActive +
                              " timeScale=" + F2(Time.timeScale) + " player " + Fmt(player.transform.position) + " cam fwd " + Fmt(view.transform.forward) + " " + CustomerDiag();
                Log("  TIMEOUT waiting " + F1(TillWaitTimeoutSec) + " s at the till: " + diag);
                fallbackUsed = true;
                yield return Drive(FallbackSale(cycle, diag));
            }

            SaleRecord last = sales[sales.Count - 1];
            Expect(last != null && last.result != null && last.result.success, "sell: last sale record is " + (last == null || last.result == null ? "missing" : "unsuccessful: " + last.result.error));
            Expect(gm.State.player.dirtyCash >= last.result.dirtyCash, "sell: dirty cash $" + gm.State.player.dirtyCash + " < sale.dirtyCash $" + last.result.dirtyCash);

            if (fallbackUsed)
            {
                fallbackSales++;
                Pass("(FALLBACK) sale after " + F2(waited) + " s wait at the till: " + DescribeSale(last.result) + " · " + (last.viaCounterPress ? "completed by the counter [E] press on the warped customer" : "completed by SalePoint (ServeNext/autoServe) on the warped customer"));
            }
            else if (last.viaCounterPress)
            {
                tillSalesViaCounterPress++;
                Expect(till.LastStatus == ServeStatus.Served && till.LastError == "", "sell: counter reports LastStatus " + till.LastStatus + " LastError '" + till.LastError + "' after a successful counter press");
                Pass("sale at the till via counter [E] press after " + F2(waited) + " s: " + DescribeSale(last.result) + " · till.LastStatus=Served LastSoldPrice=" + till.LastSoldPrice);
            }
            else
            {
                tillSalesViaAutoServe++;
                findings.Add("cycle " + cycle + ": SalePoint.autoServe completed the sale in SalePoint.Update before the agent's counter [E] press took effect (autoServe=true in the scene; the agent " + (pressedCounter ? "did press [E] on a ready customer" : "never saw ReadyToServe before the sale") + ")");
                Pass("sale at the till via SalePoint.autoServe after " + F2(waited) + " s: " + DescribeSale(last.result) + " · (autoServe sold the front bottle in Update; agent counter press " + (pressedCounter ? "attempted" : "not needed") + ")");
            }
        }

        private IEnumerator FallbackSale(int cycle, string diag)
        {
            fallbackCount++;
            findings.Add("cycle " + cycle + ": no walk-in customer completed a sale within " + F1(TillWaitTimeoutSec) + " s at the till (" + diag + ") — fell back to CustomerSpawner.SpawnOne() + NavMeshAgent.Warp like CoreLoopPlayModeTests.CoreLoop_Sale_CustomerBuys");
            int salesBefore = sales.Count;
            if (spawner.enabled)
            {
                spawner.enabled = false; // stop the cadence so only the spawned customer is in line (same as CoreLoopPlayModeTests test 3)
            }
            int spawns = 0;
            if (salePoint.QueueLength == 0)
            {
                CustomerBrain spawned = spawner.SpawnOne();
                Expect(spawned != null, "sell fallback: CustomerSpawner.SpawnOne() returned null (spawnPoints / salePoint / body source wiring)");
                spawns++;
                Log("  FALLBACK (simulated) CustomerSpawner.SpawnOne() → budget $" + spawned.Budget + " queueIndex " + spawned.QueueIndex);
            }

            float walkDeadline = Time.realtimeSinceStartup + 25f;
            bool warpedToSlot = false;
            bool warpedToServe = false;
            while (Time.realtimeSinceStartup < walkDeadline && sales.Count == salesBefore)
            {
                CustomerBrain c = salePoint.FrontCustomer;
                if (c == null)
                {
                    if (spawns < 6)
                    {
                        CustomerBrain again = spawner.SpawnOne();
                        if (again != null)
                        {
                            spawns++;
                            warpedToSlot = false;
                            warpedToServe = false;
                            Log("  FALLBACK (simulated) next customer SpawnOne() → budget $" + again.Budget);
                        }
                    }
                    if (Time.realtimeSinceStartup >= walkDeadline) break;
                    yield return null;
                    continue;
                }
                if (c.LastDeclinedPrice < 0)
                {
                    NavMeshAgent agent = c.Agent;
                    if (agent != null && agent.isOnNavMesh)
                    {
                        if (!warpedToSlot && c.State == NpcState.Travel)
                        {
                            warpedToSlot = true;
                            Vector3 slot = salePoint.QueueSlotPosition(0, salePoint.ServePosition);
                            agent.Warp(slot);
                            c.SetDestination(slot);
                            Log("  FALLBACK (simulated) NavMeshAgent.Warp front customer to queue slot 0 " + Fmt(slot));
                        }
                        else if (!warpedToServe && c.State == NpcState.Buy && !c.IsAtServePoint)
                        {
                            warpedToServe = true;
                            Vector3 serve = salePoint.ServePosition;
                            agent.Warp(serve);
                            c.SetDestination(serve);
                            Log("  FALLBACK (simulated) NavMeshAgent.Warp front customer to the serve point " + Fmt(serve));
                        }
                    }
                    if (c.ReadyToServe)
                    {
                        if (ReferenceEquals(interactor.CurrentTarget, till))
                        {
                            inCounterCall = true;
                            interactor.Interact();
                            inCounterCall = false;
                        }
                        else
                        {
                            till.Interact();
                        }
                        if (sales.Count > salesBefore) break;
                        Log("  FALLBACK counter press did not sell: LastStatus=" + salePoint.LastStatus + " LastError='" + till.LastError + "' budget $" + c.Budget);
                    }
                }
                else
                {
                    Log("  FALLBACK customer declined at $" + c.LastDeclinedPrice + " (budget $" + c.Budget + ")");
                    warpedToSlot = false;
                    warpedToServe = false;
                }
                yield return null;
            }

            if (sales.Count == salesBefore)
            {
                Log("  FALLBACK (simulated) no sale via the customer walk; calling SalePoint.ServeNext() directly (queue=" + salePoint.QueueLength + ")");
                SaleResult direct = salePoint.ServeNext();
                Expect(sales.Count > salesBefore && direct != null && direct.success, "sell fallback: SalePoint.ServeNext() did not sell (" + (direct != null ? direct.error : "null") + ", LastStatus=" + salePoint.LastStatus + ", queue=" + salePoint.QueueLength + ")");
            }
            yield return null;
        }

        // ------------------------------------------------------------------ 3. sleep & next day

        private IEnumerator SleepAtBedAndStartDayTwo()
        {
            yield return Drive(PlacePlayer(BedAnchor, "motel bed"));
            yield return Drive(AimAtInteractable("motel bed", bed, NaturalPitchLimitDeg));
            Expect(ReferenceEquals(interactor.CurrentTarget, bed), "sleep: PlayerInteractor.CurrentTarget is '" + NameOf(interactor.CurrentTarget) + "', expected BedInteractable (prompt '" + interactor.CurrentPrompt + "')");
            Expect(interactor.CurrentPrompt == BedInteractable.DefaultPrompt, "sleep: bed prompt '" + interactor.CurrentPrompt + "' != '" + BedInteractable.DefaultPrompt + "'");
            Expect(!UIScreenRules.WorldInputBlocked, "sleep: world input is blocked at the bed (top '" + UIScreenStack.TopScreenId + "')");

            long tickBefore = gm.State.tickIndex;
            int dayBefore = GameClock.DayOf(tickBefore, gm.Config);
            int hourBefore = GameClock.HourOf(tickBefore, gm.Config);
            int cleanBefore = gm.State.player.cleanCash;
            int dirtyBefore = gm.State.player.dirtyCash;
            int bottlesBefore = gm.BottleCount;
            int xpBefore = gm.State.player.xp;

            verboseEvents = false;
            sleepEventCount = 0;
            interactor.Interact(); // real [E] on the bed: BedInteractable.Interact -> GameManager.Sleep() (next 07:00) + save + autosave + summary
            verboseEvents = true;

            long tickAfter = gm.State.tickIndex;
            Expect(bed.LastError == "", "sleep: BedInteractable.LastError='" + bed.LastError + "'");
            Expect(bed.LastTicksSlept > 0, "sleep: bed slept " + bed.LastTicksSlept + " ticks (expected > 0)");
            Expect(tickAfter == tickBefore + bed.LastTicksSlept, "sleep: tick " + tickAfter + " != " + tickBefore + " + slept " + bed.LastTicksSlept);
            int dayAfter = GameClock.DayOf(tickAfter, gm.Config);
            int hourAfter = GameClock.HourOf(tickAfter, gm.Config);
            Expect(dayAfter == dayBefore + 1 && hourAfter == gm.Config.wakeHour, "sleep: expected Day " + (dayBefore + 1) + " " + Hour2(gm.Config.wakeHour) + " after sleeping, got Day " + dayAfter + " " + Hour2(hourAfter) + " (tick " + tickAfter + ")");
            Pass("sleep [E] on the bed: Day " + dayBefore + " " + Hour2(hourBefore) + " → Day " + dayAfter + " " + Hour2(hourAfter) + " (+" + bed.LastTicksSlept + " ticks, tick " + tickAfter +
                ") · clean $" + cleanBefore + " → $" + gm.State.player.cleanCash + ", dirty $" + dirtyBefore + " → $" + gm.State.player.dirtyCash + ", bottles " + bottlesBefore + " → " + gm.BottleCount + ", xp " + xpBefore + " → " + gm.State.player.xp + ", sleep-simulation events " + sleepEventCount);

            SleepSummaryUI summary = SleepSummaryUI.Instance;
            if (bed.LastSummaryShown && summary != null && summary.IsVisible)
            {
                string kicker = summary.KickerText != null ? summary.KickerText.text : "";
                string title = summary.TitleText != null ? summary.TitleText.text : "";
                Log("  Sleep Summary opened: \"" + kicker + " / " + title + "\", " + summary.LineCount + " body lines, timeScale=" + F1(Time.timeScale) + ", top '" + UIScreenStack.TopScreenId + "'");
                summary.Close(); // Wake Up (the button's handler)
                yield return null;
                yield return null;
                Expect(!summary.IsVisible, "sleep: SleepSummaryUI still visible after Wake Up / Close()");
                Expect(Mathf.Approximately(Time.timeScale, 1f), "sleep: Time.timeScale is " + F2(Time.timeScale) + " after closing the Sleep Summary (expected 1)");
                Expect(!UIScreenRules.WorldInputBlocked, "sleep: world input still blocked after closing the Sleep Summary (top '" + UIScreenStack.TopScreenId + "')");
                Pass("Sleep Summary closed (Wake Up): timeScale " + F1(Time.timeScale) + ", world input unblocked");
            }
            else
            {
                findings.Add("sleep: Sleep Summary panel did not open after Sleep() (bed.LastSummaryShown=" + bed.LastSummaryShown + ", SleepSummaryUI.Instance=" + (summary != null) + ")");
                Log("  note: Sleep Summary panel did not open (bed.LastSummaryShown=" + bed.LastSummaryShown + ", instance=" + (summary != null) + ")");
            }

            // Day 2 wake hour: shops are shut at 07:00; advance one tick to 08:00
            Expect(!gm.IsShopOpenNow, "day 2: shops should be shut right after waking at " + Hour2(hourAfter) + " (IsShopOpenNow=" + gm.IsShopOpenNow + ")");
            bool adv = gm.AdvanceTick();
            int hour2 = GameClock.HourOf(gm.State.tickIndex, gm.Config);
            Expect(adv && gm.IsShopOpenNow && hour2 == gm.Config.shopsOpenHour, "day 2: AdvanceTick from the wake hour to the shop-open hour failed (ok=" + adv + ", hour " + hour2 + ", IsShopOpenNow=" + gm.IsShopOpenNow + ", tick " + gm.State.tickIndex + ")");
            Log("clock: Day " + GameClock.DayOf(gm.State.tickIndex, gm.Config) + " " + Hour2(hour2) + " (tick " + gm.State.tickIndex + ", IsShopOpenNow=" + gm.IsShopOpenNow + ")");
        }

        // =========================================================================================
        // Agent body: stand at an anchor, aim the real camera at the interactable, verify the ray
        // =========================================================================================

        private IEnumerator PlacePlayer(Vector3 anchor, string label)
        {
            controller.enabled = false;
            player.transform.position = anchor;
            player.transform.rotation = Quaternion.identity;
            controller.enabled = true;
            for (int i = 0; i < 4; i++) yield return null;
            Vector3 settled = player.transform.position;
            Vector3 delta = settled - anchor;
            delta.y = 0f;
            if (delta.magnitude > 0.5f || Mathf.Abs(settled.y - anchor.y) > 0.3f)
            {
                string msg = label + ": standing anchor " + Fmt(anchor) + " is obstructed/unstable — the CharacterController settled at " + Fmt(settled) + " (moved " + F2(delta.magnitude) + " m horizontally, " + F2(settled.y - anchor.y) + " m vertically)";
                findings.Add(msg);
                Log("  UX FINDING " + msg);
            }
        }

        /// <summary>
        /// Faces the interactable's collider centre horizontally (the natural way a player walks up to a station),
        /// then lets PlayerInteractor.Update() raycast: first at eye level (pitch 0), then a natural sweep of at most
        /// +/-naturalLimitDeg. If only a steeper angle works, logs a UX finding and aims precisely so the loop continues.
        /// </summary>
        private IEnumerator AimAtInteractable(string label, IInteractable expected, float naturalLimitDeg)
        {
            Component expectedComponent = expected as Component;
            Expect(expectedComponent != null, "aim(" + label + "): interactable is not a UnityEngine Component");
            Collider col = expectedComponent.GetComponent<Collider>();
            if (col == null) col = expectedComponent.GetComponentInChildren<Collider>(true);
            Expect(col != null, "aim(" + label + "): " + expectedComponent.GetType().Name + " has no Collider for the 3 m raycast");
            Vector3 center = col.bounds.center;
            Vector3 eye = view.transform.position;
            Vector3 flat = center - eye;
            flat.y = 0f;
            float yaw = flat.sqrMagnitude > 1e-6f ? NormalizeYaw(Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg) : player.transform.eulerAngles.y;

            // 1) level look: what the player sees when facing the station
            SetLook(yaw, 0f);
            yield return null;
            yield return null;
            bool natural = ReferenceEquals(interactor.CurrentTarget, expected);
            float hitPitch = 0f;
            string targetAtLevel = NameOf(interactor.CurrentTarget);

            // 2) natural look sweep within +/-naturalLimitDeg. Unity convention: positive camera X Euler pitch = look DOWN.
            //    Look down first (stations sit below eye level), then up.
            if (!natural)
            {
                for (int pass = 0; pass < 2 && !natural; pass++)
                {
                    float direction = pass == 0 ? 1f : -1f;
                    for (float angle = NaturalPitchStepDeg; angle <= naturalLimitDeg + 1e-3f; angle += NaturalPitchStepDeg)
                    {
                        float p = direction * angle;
                        SetLook(yaw, p);
                        yield return null;
                        yield return null;
                        if (ReferenceEquals(interactor.CurrentTarget, expected))
                        {
                            natural = true;
                            hitPitch = p;
                            break;
                        }
                    }
                }
                if (!natural)
                {
                    SetLook(yaw, 0f);
                    yield return null;
                    yield return null;
                }
            }

            // 3) not reachable with a natural look: log the UX finding, aim at the collider centre, keep going on the real raycast
            if (!natural)
            {
                eye = view.transform.position;
                Vector3 to = center - eye;
                float horizontal = new Vector2(to.x, to.z).magnitude;
                // positive Euler X pitch = look down, so a centre below the eye gives a positive angle here
                float pitchToCenter = Mathf.Clamp(Mathf.Atan2(-to.y, Mathf.Max(horizontal, 1e-4f)) * Mathf.Rad2Deg, -85f, 85f);
                SetLook(yaw, pitchToCenter);
                yield return null;
                yield return null;
                if (ReferenceEquals(interactor.CurrentTarget, expected))
                {
                    hitPitch = pitchToCenter;
                }
                else
                {
                    float[] yawOffsets = { 0f, -4f, 4f, -10f, 10f, -20f, 20f };
                    bool found = false;
                    for (int yi = 0; yi < yawOffsets.Length && !found; yi++)
                    {
                        float tryYaw = NormalizeYaw(yaw + yawOffsets[yi]);
                        for (float p = -84f; p <= 84f && !found; p += 2f)
                        {
                            SetLook(tryYaw, p);
                            yield return null;
                            if (ReferenceEquals(interactor.CurrentTarget, expected))
                            {
                                found = true;
                                hitPitch = p;
                                yaw = tryYaw;
                            }
                        }
                    }
                }
                if (ReferenceEquals(interactor.CurrentTarget, expected))
                {
                    string finding = label + ": the raycast does not reach " + expectedComponent.GetType().Name + " at eye level or within ±" + F1(naturalLimitDeg) + "° look from the standing anchor " + Fmt(player.transform.position) +
                                     " — needed " + LookWord(hitPitch) + " (eye y " + F2(view.transform.position.y) + ", collider centre y " + F2(center.y) + "). The agent aimed there to continue; a player would have to stare steeply at the floor.";
                    findings.Add(finding);
                    Log("  UX FINDING " + finding);
                }
                else
                {
                    Expect(false, "aim(" + label + "): PlayerInteractor raycast never targeted " + expectedComponent.GetType().Name + " from anchor " + Fmt(player.transform.position) + " (yaw " + F1(yaw) + "°, swept ±84° pitch and ±20° yaw; level look saw '" + targetAtLevel + "', eye " + Fmt(view.transform.position) + ", collider centre " + Fmt(center) + ", " + RayDiag(col) + ")");
                }
            }

            string hit = RayDiag(col);
            if (natural && Mathf.Abs(hitPitch) < 0.01f)
                Log("  aim: stand " + Fmt(player.transform.position) + " yaw " + F1(yaw) + "°, level look (pitch 0°) → " + hit);
            else if (natural)
                Log("  aim: stand " + Fmt(player.transform.position) + " yaw " + F1(yaw) + "°, level look saw '" + targetAtLevel + "', " + LookWord(hitPitch) + " → " + hit + " [within natural ±" + F1(naturalLimitDeg) + "°]");
            else
                Log("  aim: stand " + Fmt(player.transform.position) + " yaw " + F1(yaw) + "°, precise " + LookWord(hitPitch) + " → " + hit + " [outside natural ±" + F1(naturalLimitDeg) + "° — UX finding]");

            // prompt path: CurrentPrompt must mirror IInteractable.GetPromptText() and the prompt must have been raised on GameEvents
            yield return null;
            string expectedPrompt = expected.GetPromptText() ?? "";
            string currentPrompt = interactor.CurrentPrompt ?? "";
            Expect(currentPrompt == expectedPrompt, "aim(" + label + "): interactor.CurrentPrompt '" + currentPrompt + "' != " + expectedComponent.GetType().Name + ".GetPromptText() '" + expectedPrompt + "'");
            if (expectedPrompt.Length > 0)
                Expect(lastPromptRaised == expectedPrompt, "aim(" + label + "): GameEvents.OnInteractionPromptChanged last raised '" + lastPromptRaised + "' (expected '" + expectedPrompt + "')");
            if (hud != null)
            {
                string hudText = hud.PromptText != null ? hud.PromptText.text : "";
                Log("  prompt: \"" + currentPrompt + "\" raised on GameEvents (HUD prompt pill visible=" + hud.PromptVisible + ", text \"" + hudText + "\")");
            }
            else
            {
                Log("  prompt: \"" + currentPrompt + "\" raised on GameEvents (no HudController found)");
            }
        }

        private void SetLook(float yawDeg, float pitchDeg)
        {
            player.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            view.transform.localRotation = Quaternion.Euler(pitchDeg, 0f, 0f);
        }

        private string RayDiag(Collider expectedCol)
        {
            Transform origin = view.transform;
            int layer = expectedCol.gameObject.layer;
            RaycastHit[] hits = Physics.RaycastAll(origin.position, origin.forward, 3f, 1 << layer, QueryTriggerInteraction.Collide);
            if (hits == null || hits.Length == 0) return "no hit on layer " + layer + " '" + LayerMask.LayerToName(layer) + "' within 3 m";
            RaycastHit best = hits[0];
            for (int i = 1; i < hits.Length; i++) if (hits[i].distance < best.distance) best = hits[i];
            IInteractable target = best.collider.GetComponentInParent<IInteractable>();
            return "ray hits '" + best.collider.name + "' (" + (target != null ? target.GetType().Name : "no IInteractable") + ") at " + F2(best.distance) + " m on layer " + layer + " '" + LayerMask.LayerToName(layer) + "'";
        }

        // =========================================================================================
        // Events / hooks
        // =========================================================================================

        private void Hook()
        {
            if (hooked) return;
            hooked = true;
            if (salePoint != null) salePoint.Sold += HandleSold;
            GameEvents.OnWorldEvent += HandleWorldEvent;
            GameEvents.OnInteractionPromptChanged += HandlePromptChanged;
        }

        private void Unhook()
        {
            if (!hooked) return;
            hooked = false;
            if (salePoint != null) salePoint.Sold -= HandleSold;
            GameEvents.OnWorldEvent -= HandleWorldEvent;
            GameEvents.OnInteractionPromptChanged -= HandlePromptChanged;
        }

        private void HandleSold(SaleResult sale)
        {
            SaleRecord rec = new SaleRecord();
            rec.result = sale;
            rec.viaCounterPress = inCounterCall;
            rec.cycle = currentCycle;
            rec.tick = gm != null && gm.State != null ? gm.State.tickIndex : 0L;
            sales.Add(rec);
            Log("  [SalePoint.Sold] " + DescribeSale(sale) + " · via " + (inCounterCall ? "SaleCounterInteractable.Interact() counter [E] press" : "SalePoint.Update autoServe") + " · tick " + rec.tick);
        }

        private void HandleWorldEvent(WorldEvent evt)
        {
            if (evt == null) return;
            worldEvents.Add(evt);
            if (!verboseEvents)
            {
                sleepEventCount++;
                return;
            }
            Log("  [WorldEvent] tick " + evt.tick + " · " + evt.type + " · " + evt.cityId + " · " + evt.actorId + " → " + evt.targetId + " · \"" + evt.summary + "\"");
        }

        private void HandlePromptChanged(string prompt)
        {
            lastPromptRaised = prompt ?? "";
        }

        // =========================================================================================
        // Assertions, logging, transcript
        // =========================================================================================

        private void Expect(bool condition, string message)
        {
            if (condition) return;
            failedStep = message;
            Log("  FAIL " + message);
            WriteTranscript();
            throw new AssertionException("[agent] " + message);
        }

        private void Pass(string message)
        {
            passCount++;
            Log("  PASS " + message);
        }

        private void Log(string line)
        {
            transcript.AppendLine("[agent] " + line);
            Debug.Log("[agent] " + line);
        }

        private string TranscriptPath()
        {
            return Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "docs", "playtest", "agent-run.md"));
        }

        private void WriteTranscript()
        {
            bool ok = failedStep.Length == 0 && transcriptComplete;
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# Agent playthrough — City_Ashford, Chapter 1 loop (buy → mix → sell → sleep → next-day buy)");
            sb.AppendLine();
            sb.AppendLine("- test: `Underlord.Tests.PlayMode.AgentPlaythroughPlayModeTests.AgentPlaythrough_Chapter1_BuyMixSellSleepRepurchase` (Unity PlayMode, batchmode `-nographics`, real `City_Ashford` scene)");
            sb.AppendLine("- run start (UTC): " + runStartedUtc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            if (runStartedRealtime > 0f)
                sb.AppendLine("- wall time at write: " + F1(Time.realtimeSinceStartup - runStartedRealtime) + " s (real seconds since the agent started)");
            sb.AppendLine("- policy: a test coroutine stands the player at each station's documented anchor, faces the object, lets the real `PlayerInteractor.Update()` raycast (3 m, Interactable layer) fill `CurrentTarget`, and presses `PlayerInteractor.Interact()` ([E]) or the real UI keys (`VendorScreenUI.HandleKey`).");
            sb.AppendLine("- determinism: `CoreTickDriver` and `WorldTicker` are disabled and Core ticks are advanced by hand; `MixStationInput` is disabled and pour/shake go through `MixStation.SetPourHeld` / `BeginShake` / `LockShakeAt(0.5)`.");
            sb.AppendLine("- overwritten by every run of this test; do not edit by hand.");
            sb.AppendLine();
            sb.AppendLine("```");
            sb.Append(transcript);
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("## Result");
            sb.AppendLine("- status: **" + (ok ? "PASS" : "FAIL") + "**" + (failedStep.Length > 0 ? " — " + failedStep : ""));
            sb.AppendLine("- PASS lines: " + passCount + " · sales observed: " + sales.Count + " · till sales via counter [E] press: " + tillSalesViaCounterPress + " · via autoServe: " + tillSalesViaAutoServe + " · via fallback: " + fallbackSales);
            sb.AppendLine();
            sb.AppendLine("## Final state");
            if (gm != null && gm.State != null && gm.State.player != null && gm.Config != null)
            {
                PlayerProgress p = gm.State.player;
                long tick = gm.State.tickIndex;
                string stepId = gm.StoryStep != null ? gm.StoryStep.Id : "";
                sb.AppendLine("- day " + GameClock.DayOf(tick, gm.Config) + " · " + Hour2(GameClock.HourOf(tick, gm.Config)) + " · tick " + tick +
                              " · clean $" + p.cleanCash + " · dirty $" + p.dirtyCash +
                              " · bottles " + SafeBottleCount() + " · ingredients " + SafeIngredientTotal() +
                              " · recipes discovered " + (p.discoveredRecipeIds != null ? p.discoveredRecipeIds.Count : 0) +
                              " · story step " + gm.StoryStepIndex + "/" + gm.StoryStepCount + " (" + stepId + ")" +
                              " · XP " + p.xp + " · level " + p.level + " · respect " + p.respect);
                if (gm.Ledger != null)
                    sb.AppendLine("- today's ledger: salesUnits " + gm.Ledger.salesUnits + " · salesDirty $" + gm.Ledger.salesDirty + " · salesClean $" + gm.Ledger.salesClean + " · spendOther $" + gm.Ledger.spendOther);
            }
            else
            {
                sb.AppendLine("- no GameManager state");
            }
            sb.AppendLine();
            sb.AppendLine("## Findings / friction (non-fatal — see Result for hard failures)");
            if (findings.Count == 0) sb.AppendLine("- none");
            else for (int i = 0; i < findings.Count; i++) sb.AppendLine("- " + findings[i]);
            sb.AppendLine();
            sb.AppendLine("## Real vs simulated");
            sb.AppendLine("- REAL gameplay path: scene load + title dismiss; PlayerInteractor 3 m raycast with layer mask 8, CurrentTarget and GameEvents interaction prompt; ShopCounterInteractable.Interact → VendorScreenUI.OpenForCounter; VendorScreenUI key API (D/S/W/Q/Tab/X/Z/Return/Escape/E) → BuySelected → Core purchases (TrySpend + AddBottle/AddIngredient); HotbarHudUI cells + pouch; MixStation [E] LoadBase, hold-pour (SetPourHeld), [E] AddIngredient (Core stock consumption), BeginShake, lock, [E] CollectIntoInventory; Core MixCalculator pricing; real CustomerSpawner cadence + CustomerBrain NavMesh walk + SalePoint queue + SaleCounterInteractable.Interact / autoServe + GameManager.Sell; DailyLedger; BedInteractable.Interact → GameManager.Sleep → day rollover → SleepSummaryUI → Wake Up → next-day purchase.");
            sb.AppendLine("- SIMULATED / ASSISTED: ticks advanced by hand (CoreTickDriver + WorldTicker disabled); player teleported to anchors; camera yaw/pitch set directly instead of mouse look; pour held via MixStation.SetPourHeld (no hardware input); shake lock placed with MixStation.LockShakeAt(0.5) instead of timing the live needle; Sleep Summary dismissed with Close() (the Wake Up handler); sale fallback used: " + (fallbackCount == 0 ? "none" : fallbackCount + " time(s) — CustomerSpawner.SpawnOne() + NavMeshAgent.Warp (and SalePoint.ServeNext() only if the warp walk also failed), marked FALLBACK in the transcript") + ".");
            sb.AppendLine();
            sb.AppendLine("## Reproduce");
            sb.AppendLine("```");
            sb.AppendLine("pkill -9 -f \"Unity.app/Contents/MacOS/Unity\"; rm -f game/Temp/UnityLockfile");
            sb.AppendLine("\"/Applications/Unity/Hub/Editor/6000.7.1f1/Unity.app/Contents/MacOS/Unity\" -batchmode -nographics -projectPath game -runTests -testPlatform PlayMode -testResults <results.xml> -logFile <unity.log>");
            sb.AppendLine("```");
            try
            {
                string path = TranscriptPath();
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(path, sb.ToString());
            }
            catch (Exception e)
            {
                Debug.LogWarning("[agent] could not write transcript: " + e.Message);
            }
        }

        private int SafeBottleCount()
        {
            try { return gm.BottleCount; } catch (Exception) { return -1; }
        }

        private int SafeIngredientTotal()
        {
            try { return gm.IngredientTotal; } catch (Exception) { return -1; }
        }

        // =========================================================================================
        // Small helpers
        // =========================================================================================

        private int Wallet()
        {
            return gm.State.player.cleanCash + gm.State.player.dirtyCash;
        }

        private string Clock()
        {
            long tick = gm.State.tickIndex;
            return "Day " + GameClock.DayOf(tick, gm.Config) + " " + Hour2(GameClock.HourOf(tick, gm.Config));
        }

        private string StateLine()
        {
            return "day " + GameClock.DayOf(gm.State.tickIndex, gm.Config) + " " + Hour2(GameClock.HourOf(gm.State.tickIndex, gm.Config)) + " (tick " + gm.State.tickIndex + ") · clean $" + gm.State.player.cleanCash + " · dirty $" + gm.State.player.dirtyCash +
                   " · bottles " + gm.BottleCount + " · ingredients " + gm.IngredientTotal + " · story step " + gm.StoryStepIndex + "/" + gm.StoryStepCount + " · xp " + gm.State.player.xp;
        }

        private string CustomerDiag()
        {
            StringBuilder sb = new StringBuilder();
            IReadOnlyList<CustomerBrain> active = spawner.ActiveCustomers;
            if (active != null && active.Count > 0)
            {
                for (int i = 0; i < active.Count; i++)
                {
                    CustomerBrain c = active[i];
                    if (c == null) continue;
                    NavMeshAgent a = c.Agent;
                    if (sb.Length > 0) sb.Append("; ");
                    sb.Append("#").Append(i).Append(" ").Append(c.State).Append(" q").Append(c.QueueIndex).Append(" budget $").Append(c.Budget)
                      .Append(" atServe=").Append(c.IsAtServePoint).Append(" surface=").Append(c.ReadyToServe)
                      .Append(" agent=").Append(a == null ? "null" : (a.enabled ? (a.isOnNavMesh ? "on-mesh remaining " + F1(a.remainingDistance) : "off-mesh") : "disabled"))
                      .Append(" pos=").Append(Fmt(c.transform.position));
                }
            }
            else
            {
                sb.Append("no active customers");
            }
            return sb.ToString();
        }

        private static string DescribeSale(SaleResult s)
        {
            if (s == null) return "null";
            return (s.success ? "SOLD" : "FAILED") + " price $" + s.price + " paid $" + s.paid + " (base $" + s.basePrice + ", market ×" + F2(s.marketModifier) + ") Q" + F2(s.quality) +
                   " dominant ingredient '" + s.dominantIngredientId + "' effect '" + s.dominantEffectId + "' resolved '" + s.resolvedEffectId + "'" +
                   (s.firstSaleOfRecipe ? " [first sale of recipe, xp +" + s.xpAwarded + "]" : " [xp +" + s.xpAwarded + "]") +
                   " → dirty $" + s.dirtyCash + ", clean $" + s.cleanCash;
        }

        private static PouchChip FindChip(PouchView pouch, string ingredientId)
        {
            if (pouch == null || pouch.Chips == null) return null;
            for (int i = 0; i < pouch.Chips.Count; i++)
            {
                PouchChip c = pouch.Chips[i];
                if (c != null && c.IngredientId == ingredientId) return c;
            }
            return null;
        }

        private static string ChipList(PouchView pouch)
        {
            if (pouch == null || pouch.Chips == null || pouch.Chips.Count == 0) return "no chips";
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < pouch.Chips.Count; i++)
            {
                PouchChip c = pouch.Chips[i];
                if (c == null) continue;
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(c.IngredientId).Append(" ").Append(c.CountText);
            }
            if (pouch.Overflow > 0) sb.Append(" (+").Append(pouch.Overflow).Append(" more)");
            return sb.ToString();
        }

        private static bool Contains(IEnumerable<string> list, string value)
        {
            if (list == null) return false;
            foreach (string item in list) if (item == value) return true;
            return false;
        }

        private static string Join(IEnumerable<string> list)
        {
            if (list == null) return "";
            StringBuilder sb = new StringBuilder();
            foreach (string item in list)
            {
                if (sb.Length > 0) sb.Append("+");
                sb.Append(item);
            }
            return sb.ToString();
        }

        private static string NameOf(IInteractable target)
        {
            if (ReferenceEquals(target, null)) return "null";
            UnityEngine.Object o = target as UnityEngine.Object;
            if (!ReferenceEquals(o, null) && o == null) return "destroyed";
            return target.GetType().Name;
        }

        private static float NormalizeYaw(float yaw)
        {
            yaw %= 360f;
            if (yaw < 0f) yaw += 360f;
            return yaw;
        }

        private static string Hour2(int hour)
        {
            int h = ((hour % 24) + 24) % 24;
            return h.ToString("00", CultureInfo.InvariantCulture) + ":00";
        }

        private static string F1(float v)
        {
            return v.ToString("0.0", CultureInfo.InvariantCulture);
        }

        private static string F2(float v)
        {
            return v.ToString("0.00", CultureInfo.InvariantCulture);
        }

        /// <summary>Camera X Euler pitch in degrees: positive = look down (Unity), negative = look up.</summary>
        private static string LookWord(float cameraPitchDeg)
        {
            if (Mathf.Abs(cameraPitchDeg) < 0.05f) return "level look (pitch 0°)";
            return cameraPitchDeg > 0f ? "look down " + F1(cameraPitchDeg) + "°" : "look up " + F1(-cameraPitchDeg) + "°";
        }

        private static string Fmt(Vector3 v)
        {
            return "(" + F2(v.x) + ", " + F2(v.y) + ", " + F2(v.z) + ")";
        }

        private static string OneLine(string s)
        {
            return (s ?? "").Replace("\r", "").Replace("\n", " | ");
        }

        private static T FindFirst<T>() where T : UnityEngine.Object
        {
            T[] found = UnityEngine.Object.FindObjectsByType<T>(FindObjectsSortMode.None);
            return found.Length > 0 ? found[0] : null;
        }

        private static T[] FindAll<T>() where T : UnityEngine.Object
        {
            return UnityEngine.Object.FindObjectsByType<T>(FindObjectsSortMode.None);
        }

        /// <summary>
        /// Drives a nested agent iterator from the test coroutine, flattening nested IEnumerators so every
        /// exception (AssertionException from Expect) propagates straight to the PlayMode test runner.
        /// </summary>
        private static IEnumerator Drive(IEnumerator inner)
        {
            Stack<IEnumerator> stack = new Stack<IEnumerator>();
            stack.Push(inner);
            while (stack.Count > 0)
            {
                IEnumerator top = stack.Peek();
                if (!top.MoveNext())
                {
                    stack.Pop();
                    continue;
                }
                object current = top.Current;
                IEnumerator nested = current as IEnumerator;
                if (nested != null)
                {
                    stack.Push(nested);
                    continue;
                }
                yield return current;
            }
        }
    }
}
