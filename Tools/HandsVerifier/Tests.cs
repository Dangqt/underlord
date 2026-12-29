using System;
using System.Collections.Generic;
using System.Reflection;
using Underlord.Core;
using Underlord.Gameplay;
using Underlord.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Underlord.HandsVerifier
{
    /// <summary>Wave A hands-loop verifier tests (format copy, HUD strings, ticker lock + sleep jump, shop hours, trash collector, stash container).</summary>
    public static partial class Tests
    {
        internal static readonly string ScriptsDir = "/Users/honzanovak/underlord/game/Assets/_Project/Scripts";
        private static readonly List<MonoBehaviour> _attached = new List<MonoBehaviour>();

        public static void Setup()
        {
            ResetStatics();
        }

        public static void Teardown()
        {
            ResetStatics();
        }

        private static void ResetStatics()
        {
            for (int i = 0; i < _attached.Count; i++)
            {
                try { InvokePrivate(_attached[i], "OnDisable"); }
                catch { /* component has no OnDisable */ }
            }
            _attached.Clear();
            UnityEngine.Object.SceneObjects.Clear();
            UnityEngine.Time.deltaTime = 0f;
            UnityEngine.Debug.Clear();
            GameEvents.Reset();
            MinigameDirector.ResetForTests();
            SetInstance(null);
        }

        public static List<KeyValuePair<string, Action>> All()
        {
            List<KeyValuePair<string, Action>> l = new List<KeyValuePair<string, Action>>();
            // --- HandsPromptFormat (pure copy)
            l.Add(T("HandsFormat_TrashStrings_Table", HandsFormat_TrashStrings_Table));
            l.Add(T("HandsFormat_StashStrings_Table", HandsFormat_StashStrings_Table));
            l.Add(T("HandsFormat_Hours_Shop_Warehouse_Table", HandsFormat_Hours_Shop_Warehouse_Table));
            l.Add(T("HandsFormat_LabelParity_WorldLabelPresets_Hands", HandsFormat_LabelParity_WorldLabelPresets_Hands));
            // --- HudFormat day-clock suffix + WorldCycleHud pure helpers
            l.Add(T("HudFormat_DayClockWithPhase_Table", HudFormat_DayClockWithPhase_Table));
            l.Add(T("HudFormat_PhaseHint_CustomHours_And_NullCfg", HudFormat_PhaseHint_CustomHours_And_NullCfg));
            l.Add(T("WorldCycleHud_PhaseLineFor_Table", WorldCycleHud_PhaseLineFor_Table));
            l.Add(T("HudController_UsesDayClockWithPhase_SourceCheck", HudController_UsesDayClockWithPhase_SourceCheck));
            // --- WorldTicker: Core clock lock + sleep jump
            l.Add(T("Ticker_Lock_0400_NoTick_IsLockedIsPaused_NotBlocked", Ticker_Lock_0400_NoTick_IsLockedIsPaused_NotBlocked));
            l.Add(T("Ticker_Sleep_WakesAt0700_ResetsPartialCycle_NoReport", Ticker_Sleep_WakesAt0700_ResetsPartialCycle_NoReport));
            l.Add(T("Ticker_LockedTick_SecondTickInFrame_RefusedNotCounted", Ticker_LockedTick_SecondTickInFrame_RefusedNotCounted));
            l.Add(T("Ticker_Sleep_DropsPartialAccumulator_FreshCycleAfterWake", Ticker_Sleep_DropsPartialAccumulator_FreshCycleAfterWake));
            l.Add(T("Ticker_ExternalAdvanceTick_ResetsPartialCycle", Ticker_ExternalAdvanceTick_ResetsPartialCycle));
            l.Add(T("Ticker_ExistingApi_And_Blockers_Unchanged", Ticker_ExistingApi_And_Blockers_Unchanged));
            l.Add(T("Ticker_NoGame_IsLockedFalse_UpdateNoOp", Ticker_NoGame_IsLockedFalse_UpdateNoOp));
            l.Add(T("Ticker_CycleRollover_Unlocked_ReportAndPause", Ticker_CycleRollover_Unlocked_ReportAndPause));
            // --- Ada UI/UX audit M-3: deferred cycle report + WorldReportUI / CrisisModalUI key guards
            l.Add(T("AuditM3_Ticker_ReportDeferred_WhileLiveOverlayOpen_ShownAfterClose", AuditM3_Ticker_ReportDeferred_WhileLiveOverlayOpen_ShownAfterClose));
            l.Add(T("AuditM3_Ticker_ReportDeferred_ForFrontMenu_ShownAfter", AuditM3_Ticker_ReportDeferred_ForFrontMenu_ShownAfter));
            l.Add(T("AuditM3_Ticker_PendingReport_DroppedOnStateReplaced", AuditM3_Ticker_PendingReport_DroppedOnStateReplaced));
            l.Add(T("AuditM3_WorldReportUI_LegacyKeysGatedBySoleTopScreen", AuditM3_WorldReportUI_LegacyKeysGatedBySoleTopScreen));
            l.Add(T("AuditM3_CrisisModalUI_KeysGated_AndBlockedByOpenScreen", AuditM3_CrisisModalUI_KeysGated_AndBlockedByOpenScreen));
            l.Add(T("AuditM3_WorldTicker_DefersReport_SourceGuard", AuditM3_WorldTicker_DefersReport_SourceGuard));
            // --- WorldCycleHud instance with real ticker + Core
            l.Add(T("Hud_Locked_PausedSleep_And_LockedPhaseLine_ThenWake", Hud_Locked_PausedSleep_And_LockedPhaseLine_ThenWake));
            l.Add(T("Hud_ReportPaused_WhileUnlocked_IsPausedReport", Hud_ReportPaused_WhileUnlocked_IsPausedReport));
            // --- Shop hours gate
            l.Add(T("ShopCounter_ClosedOutsideDay_PromptAndRefusal", ShopCounter_ClosedOutsideDay_PromptAndRefusal));
            l.Add(T("ShopCounter_OpenInDay_SellsAsBefore", ShopCounter_OpenInDay_SellsAsBefore));
            l.Add(T("ShopCounter_NoGame_PromptEmpty_InteractNoGame", ShopCounter_NoGame_PromptEmpty_InteractNoGame));
            // --- TrashCollectorInteractable (real Core)
            l.Add(T("TrashCollector_SiteFlow_PromptStatus_PayReset_Event", TrashCollector_SiteFlow_PromptStatus_PayReset_Event));
            l.Add(T("TrashCollector_CityWide_MultipleSites_OwnedOnly", TrashCollector_CityWide_MultipleSites_OwnedOnly));
            l.Add(T("TrashCollector_EdgeCases_Empty_NoGame_DirtyCap_Minigame", TrashCollector_EdgeCases_Empty_NoGame_DirtyCap_Minigame));
            // --- StashContainerInteractable (real Core)
            l.Add(T("Stash_CreateOnFirstInteract_DepositUpToFreeCapacity", Stash_CreateOnFirstInteract_DepositUpToFreeCapacity));
            l.Add(T("Stash_Withdraw_Public_ProductLock_Capacity_Conservation", Stash_Withdraw_Public_ProductLock_Capacity_Conservation));
            l.Add(T("Stash_Kinds_Prompts_WarehouseHours_RoomTrunkCapacities", Stash_Kinds_Prompts_WarehouseHours_RoomTrunkCapacities));
            l.Add(T("Stash_EdgeCases_NoGame_UnknownKind_NewStateRecreate", Stash_EdgeCases_NoGame_UnknownKind_NewStateRecreate));
            // --- Wave B effect visuals (pure timeline EffectMotion + id classification)
            l.AddRange(EffectVisualTests());
            // --- Wave A2 production station interactable (real Core + real MinigameDirector)
            l.AddRange(ProductionStationTests());
            // --- System 4: demanding regular flow (pure state machine + copy)
            l.AddRange(DemandingFlowTests());
            // --- System 8: law enforcement runtime (checkpoint flow + copy + SearchInteractable on real Core)
            l.AddRange(LawRuntimeTests());
            // --- UI Phase 1: container / storage screen (pure format + state + actions on real Core + stash hook)
            l.AddRange(ContainerScreenTests());
            // --- UI Phase 2: mixing / recipe bench (pure format + actions on real Core/catalog + session + lab bench hook)
            l.AddRange(RecipeBenchTests());
            // --- System 9 vehicles runtime (VehicleFormat + VehicleActions on real Core + VehicleInteractable hook)
            l.AddRange(VehicleRuntimeTests());
            // --- Phase 3 UI: Charter & Evidence Board + Contacts & Web Dossier (pure formats + real Core views)
            l.AddRange(Phase3ScreenTests());
            // --- NPC movement pass (pure NpcMovementRules + till lane geometry + serialized-field source guards)
            l.AddRange(NpcMovementTests());
            // --- Alive-NPC presence layer (pure NpcPresenceRules + NpcCharacterPresenter wiring guards)
            l.AddRange(NpcPresenceTests());
            // --- VFX spawner contract + hooks (VfxSpawner static helper, TributeDirector cash burst, domain-reload reset, source guards)
            l.AddRange(VfxSpawnerTests());
            // --- AAA Wave 3 ambient town (AmbientTownRules pure + AmbientTownAtmosphere stubbed + binder/cop/customer source guards)
            l.AddRange(AmbientTownTests());
            // --- Phase 1 HUD hotbar view-model (HotbarFormat, real Core bottles)
            RegisterHotbar(l);
            // --- Phase 1 Sleep / End-of-Day Summary (SleepSummaryLayout + real Core Sleep + BedInteractable hook)
            RegisterSleepSummary(l);
            // --- Phase 2 Busted / Arrested screen (BustedScreenFormat + real Core frisk + BustedDirector hook)
            RegisterBusted(l);
            // --- Phase 2 Weekly Tribute prompt (TributePromptFormat + real Core tribute verbs + TributeDirector)
            RegisterTributePrompt(l);
            // --- Phase 4 UI pure formatters (boot splash, loading screen, F9 dev probe)
            RegisterPhase4(l);
            // --- Hints pass: still minigame HOLD/TAP prompt copy + prefab placeholder sync
            RegisterMinigameHints(l);
            // --- HUD layering (Ada M-1): HudTitleGate hides HUD_* while a non-minigame screen >= LiveOverlay is open
            RegisterHudGate(l);
            // --- Ada UI/UX audit m-5: clickable Close/Later exit pill on the 11 modal screens (source guards)
            RegisterModalClose(l);
            // --- UI transition micro-polish: shared UiTransition helper wired into every listed screen panel
            RegisterUiTransition(l);
            // --- AAA HUD counter + heat pulse micro-polish (HudController / LawStatusHudUI / pure helpers)
            RegisterHudPolish(l);
            // --- Ada UI/UX audit M-2 + M-4: phone/tabs/map key ownership + exclusivity, WarRoom IScreen/toggle/keys (source guards)
            RegisterAuditM2M4(l);
            // --- Still-mixing tactile polish (pure MixFeel: flash / pulse / wobble / tiers / miss copy)
            RegisterMixFeel(l);
            // --- AAA Wave 4 Rocco: crosshair pulse, landing dip, ambient pumpjack nod (source guards)
            RegisterWave4Rocco(l);
            // --- AAA Wave 5 Rocco: sprint breath settle, door cue + hinge tween maths, Wave 5 hero pumpjack names (source guards)
            RegisterWave5Rocco(l);
            // --- store purchases staying in the player's inventory (real BuyOffer + hotbar/bag view-models)
            RegisterStoreInventory(l);
            // --- static source scans
            l.Add(T("Static_HandsSources_NoStateWrites_GatesWired", Static_HandsSources_NoStateWrites_GatesWired));
            return l;
        }

        private static KeyValuePair<string, Action> T(string name, Action action)
        {
            return new KeyValuePair<string, Action>(name, action);
        }

        // ------------------------------------------------------------------ fixture

        internal static BalanceConfig NewConfig()
        {
            BalanceConfig cfg = new BalanceConfig();
            cfg.startingCityId = "ashford";
            cfg.startingCleanCash = 200;
            cfg.startingDirtyCash = 500;
            cfg.dirtyCap = 5000;
            return cfg;
        }

        internal static WorldCatalog NewCatalog()
        {
            WorldCatalog c = new WorldCatalog();
            c.cities.Add(new CityData
            {
                id = "ashford",
                displayName = "Ashford",
                sceneName = "City_Ashford",
                unlockLevel = 1,
                neighbors = new List<string>(),
                startingFactionId = "reds",
                businessSites = new List<string> { "ashford_grow", "ashford_spur" }
            });
            c.factions.Add(new FactionData { id = "reds", displayName = "The Reds", startingCityId = "ashford" });
            c.sites.Add(new BusinessSiteData { siteId = "ashford_grow", cityId = "ashford", kind = "grow_op", integrityMax = 100 });
            c.sites.Add(new BusinessSiteData { siteId = "ashford_spur", cityId = "ashford", kind = "dive_bar", integrityMax = 100 });
            c.businesses.Add(new BusinessData { id = "grow_op", displayName = "Back-Room Grow", kind = "grow_op", hasLab = true });
            c.businesses.Add(new BusinessData { id = "dive_bar", displayName = "Dive Bar", kind = "dive_bar", hasLab = false });
            c.products.Add(new ProductData { id = "herb", displayName = "Herb", baseCost = 20, baseValue = 30, harvestQuality = true });
            c.products.Add(new ProductData { id = "bourbon", displayName = "Bourbon", baseCost = 10, baseValue = 18 });
            c.ingredients.Add(new IngredientData { id = "chili", displayName = "Chili", cost = 5, valueAdd = 6, potency = 3, effectId = "big_head" });
            c.ingredients.Add(new IngredientData { id = "mint", displayName = "Mint", cost = 4, valueAdd = 4, potency = 2, effectId = "hoppy" });
            c.effects.Add(new EffectData { id = "big_head", displayName = "Big Head", durationSec = 1f, headScale = 1.6f, glowEmission = 0f, hopHeight = 0f });
            c.effects.Add(new EffectData { id = "hoppy", displayName = "Hoppy", durationSec = 1.2f, headScale = 1f, glowEmission = 0f, hopHeight = 0.6f });
            return c;
        }

        internal static GameManager NewGame()
        {
            return NewGame(NewConfig());
        }

        internal static GameManager NewGame(BalanceConfig cfg)
        {
            GameManager gm = new GameManager(cfg, NewCatalog());
            gm.NewGame();
            return gm;
        }

        internal static void SetInstance(GameManager gm)
        {
            PropertyInfo p = typeof(GameManager).GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
            if (p == null) throw new Exception("GameManager.Instance not found");
            p.SetValue(null, gm);
        }

        internal static void Own(GameManager gm, string siteId)
        {
            BusinessState b = gm.State.FindBusiness(siteId, out _);
            if (b == null) throw new Exception("fixture has no site " + siteId);
            b.owner = OwnerIds.Player;
        }

        internal static void AtTick(GameManager gm, long tick)
        {
            gm.State.tickIndex = tick;
        }

        // ------------------------------------------------------------------ component helpers

        internal static T Attach<T>(string name) where T : MonoBehaviour, new()
        {
            GameObject go = new GameObject(name);
            T mb = new T();
            mb.owner = go;
            mb.name = name;
            UnityEngine.Object.Register(mb);
            _attached.Add(mb);
            return mb;
        }

        internal static T ChildComponent<T>(GameObject parent, string name) where T : MonoBehaviour, new()
        {
            GameObject go = new GameObject(name);
            T mb = new T();
            mb.owner = go;
            mb.name = name;
            return mb;
        }

        internal static WorldTicker NewTicker(float secondsPerCycle = 60f, int ticksPerCycle = 24, bool running = true,
            MonoBehaviour reportUi = null, MonoBehaviour[] pauseWhileOpen = null)
        {
            WorldTicker t = Attach<WorldTicker>("WorldTicker");
            SetField(t, "secondsPerCycle", secondsPerCycle);
            SetField(t, "ticksPerCycle", ticksPerCycle);
            SetField(t, "running", running);
            if (reportUi != null) SetField(t, "reportUi", reportUi);
            if (pauseWhileOpen != null) SetField(t, "pauseWhileOpen", pauseWhileOpen);
            InvokePrivate(t, "OnEnable");
            return t;
        }

        internal static void TickTicker(WorldTicker ticker, float dt)
        {
            UnityEngine.Time.deltaTime = dt;
            InvokePrivate(ticker, "Update");
        }

        internal static WorldReportUI NewReportStub()
        {
            WorldReportUI view = Attach<WorldReportUI>("WorldReportUI");
            return view;
        }

        internal static WorldCycleHud NewHud(WorldTicker ticker, out Text phaseText, out Text pausedText, out Image ring, out Image chipBack)
        {
            WorldCycleHud hud = Attach<WorldCycleHud>("WorldCycleHud");
            phaseText = ChildComponent<Text>(hud.gameObject, "HUD_CyclePhase");
            pausedText = ChildComponent<Text>(hud.gameObject, "HUD_CyclePaused");
            ring = ChildComponent<Image>(hud.gameObject, "HUD_CycleRing");
            chipBack = ChildComponent<Image>(hud.gameObject, "HUD_Cycle");
            SetField(hud, "ticker", ticker);
            SetField(hud, "phaseText", phaseText);
            SetField(hud, "pausedText", pausedText);
            SetField(hud, "ringImage", ring);
            SetField(hud, "pausedChipBackground", chipBack);
            InvokePrivate(hud, "Awake");
            InvokePrivate(hud, "OnEnable");
            return hud;
        }

        internal static void RefreshHud(WorldCycleHud hud)
        {
            InvokePrivate(hud, "Refresh");
        }

        internal static void SetField(object target, string fieldName, object value)
        {
            FieldInfo f = FindField(target.GetType(), fieldName);
            if (f == null) throw new Exception("no field " + fieldName + " on " + target.GetType().Name);
            f.SetValue(target, value);
        }

        internal static object GetField(object target, string fieldName)
        {
            FieldInfo f = FindField(target.GetType(), fieldName);
            if (f == null) throw new Exception("no field " + fieldName + " on " + target.GetType().Name);
            return f.GetValue(target);
        }

        private static FieldInfo FindField(Type t, string fieldName)
        {
            while (t != null)
            {
                FieldInfo f = t.GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (f != null) return f;
                t = t.BaseType;
            }
            return null;
        }

        internal static object InvokePrivate(object target, string methodName, params object[] args)
        {
            Type[] types = args == null || args.Length == 0 ? Type.EmptyTypes : Array.ConvertAll(args, a => a == null ? typeof(object) : a.GetType());
            Type t = target.GetType();
            MethodInfo m = null;
            while (t != null && m == null)
            {
                m = t.GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly, null, types, null);
                t = t.BaseType;
            }
            if (m == null) throw new Exception("no method " + methodName + " on " + target.GetType().Name);
            return m.Invoke(target, args);
        }

        internal static string ReadSource(string relativePath)
        {
            return System.IO.File.ReadAllText(System.IO.Path.Combine(ScriptsDir, relativePath));
        }
    }
}
