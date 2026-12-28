using System;
using System.Collections.Generic;
using Underlord.Core;
using Underlord.Core.Minigames;
using Underlord.Gameplay;
using Underlord.Gameplay.WorldUI;
using UnityEngine;

namespace Underlord.HandsVerifier
{
    /// <summary>
    /// Wave A2 (H-16) production station interactable tests on the REAL ProductionStationInteractable +
    /// HandsPromptFormat + Core slot rules + REAL MinigameDirector (the Core minigame engines are the
    /// real ones too). Unity itself is stubbed.
    /// </summary>
    public static partial class Tests
    {
        public static IEnumerable<KeyValuePair<string, Action>> ProductionStationTests()
        {
            List<KeyValuePair<string, Action>> l = new List<KeyValuePair<string, Action>>();
            l.Add(T("ProductionFormat_Prompts_Table_Parity_And_Fit", ProductionFormat_Prompts_Table_Parity_And_Fit));
            l.Add(T("ProductionStation_NoGame_UnknownSite_UnknownLine", ProductionStation_NoGame_UnknownSite_UnknownLine));
            l.Add(T("ProductionStation_Start_Errors_SlotCreated_Cancel_Override", ProductionStation_Start_Errors_SlotCreated_Cancel_Override));
            l.Add(T("ProductionStation_Cultivation_AllStages_RealEngines_Harvest", ProductionStation_Cultivation_AllStages_RealEngines_Harvest));
            l.Add(T("ProductionStation_FixedStage_And_Range_Props_ElixirBlock", ProductionStation_FixedStage_And_Range_Props_ElixirBlock));
            l.Add(T("ProductionStation_Tend_GrowingPrompt_StallRecovery_QualityMapping", ProductionStation_Tend_GrowingPrompt_StallRecovery_QualityMapping));
            l.Add(T("ProductionStation_AutoStages_Prompt_ManualQuality_LabLadder", ProductionStation_AutoStages_Prompt_ManualQuality_LabLadder));
            l.Add(T("ProductionStation_Harvest_Errors_FullInventory_UnknownProduct_MaxQuality", ProductionStation_Harvest_Errors_FullInventory_UnknownProduct_MaxQuality));
            l.Add(T("ProductionStation_MultiSlot_Priority_StageRange", ProductionStation_MultiSlot_Priority_StageRange));
            l.Add(T("ProductionStation_Static_SourceGuards", ProductionStation_Static_SourceGuards));
            return l;
        }

        // ------------------------------------------------------------------ fixture

        private static BalanceConfig NewProductionConfig()
        {
            BalanceConfig cfg = NewConfig();
            cfg.clockLockHour = 0;
            cfg.wakeHour = 0;
            cfg.rivalExpansionBaseChancePerMille = 0;
            cfg.undercoverChancePerMille = 0;
            cfg.startingDirtyCash = 2000;
            // Wave D Core added the hotbar slot model (hotbarSlots 8 x itemStackLimit 20 = 160). The
            // harvest-full test pins the legacy carried cap (playerBottleCap 12): hotbarSlots <= 0 is
            // Core's supported slot-less mode and keeps "bottle capacity reached (12)" deterministic.
            cfg.hotbarSlots = 0;
            return cfg;
        }

        private static void AddProdSite(WorldCatalog c, string siteId, string kind)
        {
            c.sites.Add(new BusinessSiteData { siteId = siteId, cityId = "ashford", kind = kind, integrityMax = 100, isHQ = false, sceneBindingId = siteId });
        }

        private static WorldCatalog NewProductionCatalog()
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
                businessSites = new List<string> { "ashford_grow", "ashford_shroom_cellar", "ashford_kitchen_lab", "ashford_press_room", "ashford_spur" }
            });
            c.factions.Add(new FactionData { id = "reds", displayName = "The Reds", startingCityId = "ashford" });
            AddProdSite(c, "ashford_grow", "grow");
            AddProdSite(c, "ashford_shroom_cellar", "caps_cellar");
            AddProdSite(c, "ashford_kitchen_lab", "elixir_lab");
            AddProdSite(c, "ashford_press_room", "press_room");
            AddProdSite(c, "ashford_spur", "dive_bar");
            c.businesses.Add(new BusinessData { id = "grow_op", displayName = "Back-Room Grow", kind = "grow", hasLab = true, lineId = "bud" });
            c.businesses.Add(new BusinessData { id = "caps_cellar", displayName = "Cellar", kind = "caps_cellar", hasLab = false, lineId = "shroom" });
            c.businesses.Add(new BusinessData { id = "elixir_lab", displayName = "House Elixir Lab", kind = "elixir_lab", hasLab = true, lineId = "elixir" });
            c.businesses.Add(new BusinessData { id = "press_room", displayName = "Press Room", kind = "press_room", hasLab = false, lineId = "block" });
            c.businesses.Add(new BusinessData { id = "dive_bar", displayName = "Dive Bar", kind = "dive_bar", hasLab = false });
            c.products.Add(new ProductData { id = "herb", displayName = "Heartland Green", baseCost = 8, baseValue = 24, maxIngredients = 2, harvestQuality = true, lineId = "bud" });
            c.products.Add(new ProductData { id = "caps", displayName = "Cellar Caps", baseCost = 10, baseValue = 34, maxIngredients = 2, harvestQuality = true, lineId = "shroom" });
            c.products.Add(new ProductData { id = "elixir", displayName = "House Elixir", baseCost = 14, baseValue = 52, maxIngredients = 2, harvestQuality = true, lineId = "elixir" });
            c.products.Add(new ProductData { id = "blocks", displayName = "Pressed Blocks", baseCost = 16, baseValue = 60, maxIngredients = 3, harvestQuality = true, lineId = "block" });
            return c;
        }

        private static GameManager NewProductionGame()
        {
            BalanceConfig cfg = NewProductionConfig();
            GameManager gm = new GameManager(cfg, NewProductionCatalog());
            gm.NewGame();
            SetInstance(gm);
            return gm;
        }

        private static void OwnLab(GameManager gm, string siteId, int labLevel)
        {
            Own(gm, siteId);
            SetLab(gm, siteId, labLevel);
        }

        private static void SetLab(GameManager gm, string siteId, int labLevel)
        {
            BusinessState b = gm.State.FindBusiness(siteId, out CityState city);
            if (b == null) throw new Exception("fixture has no site " + siteId);
            b.labLevel = labLevel;
        }

        private static ProductionSlot SlotOf(GameManager gm, string siteId, int index)
        {
            IReadOnlyList<ProductionSlot> slots = gm.ProductionSlots(siteId);
            if (index < 0 || index >= slots.Count) throw new Exception("no slot " + index + " on " + siteId);
            return slots[index];
        }

        private static ProductionStationInteractable NewStation(string siteId, string lineId, string stationName = null,
            int stageIndex = -1, int stageIndexEnd = -1, string tendKind = "", string promptOverride = null)
        {
            ProductionStationInteractable st = Attach<ProductionStationInteractable>("Hands_ProductionStation");
            SetField(st, "siteId", siteId);
            SetField(st, "lineId", lineId);
            if (stationName != null) SetField(st, "stationName", stationName);
            SetField(st, "stageIndex", stageIndex);
            SetField(st, "stageIndexEnd", stageIndexEnd);
            SetField(st, "tendKind", tendKind);
            if (promptOverride != null) SetField(st, "promptOverride", promptOverride);
            InvokePrivate(st, "OnEnable");
            return st;
        }

        /// <summary>Ticks the slot's current stage to productionStageTicks (waters with Core's TryTendSlot when moisture <= 32 so growth never stalls).</summary>
        private static void GrowStage(GameManager gm, string siteId, int index)
        {
            ProductionSlot slot = SlotOf(gm, siteId, index);
            int stageTicks = gm.Config.productionStageTicks < 1 ? 1 : gm.Config.productionStageTicks;
            int guard = 0;
            while (slot.progressTicks < stageTicks && guard++ < 120)
            {
                if (slot.moisture <= 32) gm.TryTendSlot(siteId, index, TendKinds.Water);
                gm.AdvanceTicks(1);
            }
            if (slot.progressTicks < stageTicks) throw new Exception("slot " + index + " on " + siteId + " did not grow to " + stageTicks + " ticks (progress " + slot.progressTicks + ", moisture " + slot.moisture + ")");
        }

        /// <summary>Drives the active Core minigame engine to its verdict (perfect = every round correct) and submits the result through MinigameDirector.</summary>
        private static MinigameResult DriveActiveMinigame(bool perfect)
        {
            IMinigame game = MinigameDirector.Active;
            if (game == null) throw new Exception("no active minigame to drive");
            int guard = 0;
            bool holding = false;
            while (game.IsRunning && guard < 400000)
            {
                guard++;
                if (!perfect)
                {
                    game.Tick(0.05f);
                    continue;
                }
                MinigameDef def = game.Def;
                if (def.Template == MinigameTemplate.TimingBar)
                {
                    game.Tick(0.01f);
                    if (game.IsRunning && game.Snapshot.InBand) game.PrimaryPress();
                }
                else if (def.Template == MinigameTemplate.ClickSort)
                {
                    game.PrimaryPress();
                }
                else if (def.Template == MinigameTemplate.SpotTheTell)
                {
                    if (game.Snapshot.Tell == 0) game.PrimaryPress();
                    else game.Select(1);
                }
                else // HoldFill
                {
                    if (!holding)
                    {
                        game.PrimaryPress();
                        holding = true;
                    }
                    else
                    {
                        game.Tick(0.01f);
                        if (game.IsRunning && game.Snapshot.InBand)
                        {
                            game.PrimaryRelease();
                            holding = false;
                        }
                    }
                }
            }
            if (!game.IsFinished) throw new Exception("active minigame did not finish: " + (game.Def != null ? game.Def.Id : "?"));
            MinigameResult result = game.Result;
            MinigameDirector.SubmitResult(result);
            return result;
        }

        /// <summary>Submits a crafted result for the active minigame (right DefId) with an exact quality - tests the quality mapping.</summary>
        private static MinigameResult FinishActiveWithQuality(float quality01)
        {
            IMinigame game = MinigameDirector.Active;
            if (game == null) throw new Exception("no active minigame");
            MinigameResult result = new MinigameResult
            {
                DefId = game.Def != null ? (game.Def.Id ?? "") : "",
                Quality = quality01,
                Success = quality01 >= MinigameRules.SuccessThreshold,
                Cancelled = false
            };
            MinigameDirector.SubmitResult(result);
            return result;
        }

        private static int CountLog(GameManager gm, string type)
        {
            int n = 0;
            for (int i = 0; i < gm.State.log.Count; i++)
            {
                if (gm.State.log[i] != null && gm.State.log[i].type == type) n++;
            }
            return n;
        }

        private static string LastLogSummary(GameManager gm, string type)
        {
            for (int i = gm.State.log.Count - 1; i >= 0; i--)
            {
                if (gm.State.log[i] != null && gm.State.log[i].type == type) return gm.State.log[i].summary ?? "";
            }
            return "";
        }

        private static string Pill(string prompt)
        {
            return "[E] " + prompt;
        }

        // ------------------------------------------------------------------ 1. pure copy

        private static void ProductionFormat_Prompts_Table_Parity_And_Fit()
        {
            // the seven station prompts mirror WorldLabelPresets (parity)
            Check.Equal(WorldLabelPresets.GrowTentPrompt, HandsPromptFormat.GrowTentPrompt, "GrowTentPrompt parity");
            Check.Equal(WorldLabelPresets.ShroomChamberPrompt, HandsPromptFormat.ShroomChamberPrompt, "ShroomChamberPrompt parity");
            Check.Equal(WorldLabelPresets.ChemStationPrompt, HandsPromptFormat.ChemStationPrompt, "ChemStationPrompt parity");
            Check.Equal(WorldLabelPresets.LabOvenPrompt, HandsPromptFormat.LabOvenPrompt, "LabOvenPrompt parity");
            Check.Equal(WorldLabelPresets.ShatterBenchPrompt, HandsPromptFormat.ShatterBenchPrompt, "ShatterBenchPrompt parity");
            Check.Equal(WorldLabelPresets.SoakVatPrompt, HandsPromptFormat.SoakVatPrompt, "SoakVatPrompt parity");
            Check.Equal(WorldLabelPresets.BrickPressPrompt, HandsPromptFormat.BrickPressPrompt, "BrickPressPrompt parity");
            Check.Equal("Tend the Grow Tent", HandsPromptFormat.GrowTentPrompt, "GrowTent prompt");
            Check.Equal("Mist the Shroom Chamber", HandsPromptFormat.ShroomChamberPrompt, "ShroomChamber prompt");
            Check.Equal("Cook at the Chem Station", HandsPromptFormat.ChemStationPrompt, "ChemStation prompt");
            Check.Equal("Bake in the Lab Oven", HandsPromptFormat.LabOvenPrompt, "LabOven prompt");
            Check.Equal("Work the Shatter Bench", HandsPromptFormat.ShatterBenchPrompt, "ShatterBench prompt");
            Check.Equal("Soak at the Vat", HandsPromptFormat.SoakVatPrompt, "SoakVat prompt");
            Check.Equal("Press a Brick", HandsPromptFormat.BrickPressPrompt, "BrickPress prompt");

            // stage prompt table (4 lines x 4 stages)
            string[][] expected =
            {
                new[] { "Tend the Grow Tent", "Tend the Grow Tent", "Tend the Grow Tent", "Tend the Grow Tent" },
                new[] { "Mist the Shroom Chamber", "Mist the Shroom Chamber", "Mist the Shroom Chamber", "Mist the Shroom Chamber" },
                new[] { "Cook at the Chem Station", "Bake in the Lab Oven", "Work the Shatter Bench", "Work the Shatter Bench" },
                new[] { "Soak at the Vat", "Press a Brick", "Press a Brick", "Press a Brick" }
            };
            string[] lines = { "bud", "shroom", "elixir", "block" };
            for (int li = 0; li < lines.Length; li++)
            {
                for (int s = 0; s < 4; s++)
                {
                    string prompt = HandsPromptFormat.ProductionStagePrompt(lines[li], s);
                    Check.Equal(expected[li][s], prompt, lines[li] + " stage " + s + " prompt");
                    Check.True(Pill(prompt).Length <= 36, "pill fits 36 for " + lines[li] + " stage " + s + " (" + Pill(prompt).Length + "): " + prompt);
                }
            }
            Check.Equal("", HandsPromptFormat.ProductionStagePrompt("bud", -1), "stage -1 -> empty");
            Check.Equal("", HandsPromptFormat.ProductionStagePrompt("bud", 4), "stage 4 -> empty");
            Check.Equal("", HandsPromptFormat.ProductionStagePrompt("cocaine", 0), "unknown line -> empty");
            Check.Equal("", HandsPromptFormat.ProductionStagePrompt(null, 0), "null line -> empty");

            // start prompts
            Check.Equal("Start the bud line", HandsPromptFormat.ProductionStartPrompt("bud"), "start bud");
            Check.Equal("Start the shroom line", HandsPromptFormat.ProductionStartPrompt("shroom"), "start shroom");
            Check.Equal("Start the elixir line", HandsPromptFormat.ProductionStartPrompt("elixir"), "start elixir");
            Check.Equal("Start the block line", HandsPromptFormat.ProductionStartPrompt("block"), "start block");
            Check.Equal("Start the bud line", HandsPromptFormat.ProductionStartPrompt(" bud "), "start trims");
            Check.Equal("Start a production slot", HandsPromptFormat.ProductionStartPrompt(""), "start blank fallback");
            Check.Equal("Start a production slot", HandsPromptFormat.ProductionStartPrompt(null), "start null fallback");
            for (int i = 0; i < lines.Length; i++)
            {
                Check.True(Pill(HandsPromptFormat.ProductionStartPrompt(lines[i])).Length <= 36, "start pill fits for " + lines[i]);
            }

            // harvest prompts (the 4 seeded product display names)
            Check.Equal("Harvest Heartland Green", HandsPromptFormat.ProductionHarvestPrompt("Heartland Green"), "harvest herb");
            Check.Equal("Harvest Cellar Caps", HandsPromptFormat.ProductionHarvestPrompt("Cellar Caps"), "harvest caps");
            Check.Equal("Harvest House Elixir", HandsPromptFormat.ProductionHarvestPrompt("House Elixir"), "harvest elixir");
            Check.Equal("Harvest Pressed Blocks", HandsPromptFormat.ProductionHarvestPrompt("Pressed Blocks"), "harvest blocks");
            Check.Equal("Harvest X", HandsPromptFormat.ProductionHarvestPrompt(" X "), "harvest trims");
            Check.Equal("Harvest", HandsPromptFormat.ProductionHarvestPrompt(""), "harvest blank fallback");
            Check.Equal("Harvest", HandsPromptFormat.ProductionHarvestPrompt(null), "harvest null fallback");
            string[] products = { "Heartland Green", "Cellar Caps", "House Elixir", "Pressed Blocks" };
            for (int i = 0; i < products.Length; i++)
            {
                Check.True(Pill(HandsPromptFormat.ProductionHarvestPrompt(products[i])).Length <= 36, "harvest pill fits for " + products[i]);
            }

            // auto prompts
            Check.Equal("Auto \u2014 lab Lv 1", HandsPromptFormat.ProductionAutoPrompt(1), "auto Lv 1");
            Check.Equal("Auto \u2014 lab Lv 2", HandsPromptFormat.ProductionAutoPrompt(2), "auto Lv 2");
            Check.Equal("Auto \u2014 lab Lv 3", HandsPromptFormat.ProductionAutoPrompt(3), "auto Lv 3");
            Check.Equal("Auto \u2014 lab Lv 0", HandsPromptFormat.ProductionAutoPrompt(-5), "auto negative clamps to 0");
            Check.True(Pill(HandsPromptFormat.ProductionAutoPrompt(3)).Length <= 36, "auto pill fits");

            // tend verbs + prompts
            Check.Equal("Water", HandsPromptFormat.ProductionTendVerb("water"), "water verb");
            Check.Equal("Spritz", HandsPromptFormat.ProductionTendVerb("mist"), "mist verb");
            Check.Equal("Heat", HandsPromptFormat.ProductionTendVerb("heat"), "heat verb");
            Check.Equal("Chill", HandsPromptFormat.ProductionTendVerb("cool"), "cool verb");
            Check.Equal("Air out", HandsPromptFormat.ProductionTendVerb("vent"), "vent verb");
            Check.Equal("Tend", HandsPromptFormat.ProductionTendVerb("sprinkle"), "unknown kind verb");
            Check.Equal("Tend", HandsPromptFormat.ProductionTendVerb(""), "empty kind verb");
            Check.Equal("Water the Grow Tent", HandsPromptFormat.ProductionTendPrompt("water", "Grow Tent"), "tend grow tent");
            Check.Equal("Spritz the Shroom Chamber", HandsPromptFormat.ProductionTendPrompt("mist", "Shroom Chamber"), "tend shroom chamber");
            Check.Equal("Heat the Chem Station", HandsPromptFormat.ProductionTendPrompt("heat", "Chem Station"), "tend chem station");
            Check.Equal("Heat the Lab Oven", HandsPromptFormat.ProductionTendPrompt("heat", "Lab Oven"), "tend lab oven");
            Check.Equal("Air out the Shatter Bench", HandsPromptFormat.ProductionTendPrompt("vent", "Shatter Bench"), "tend shatter bench");
            Check.Equal("Water the Soak Vat", HandsPromptFormat.ProductionTendPrompt("water", "Soak Vat"), "tend soak vat");
            Check.Equal("Heat the Brick Press", HandsPromptFormat.ProductionTendPrompt("heat", "Brick Press"), "tend brick press");
            Check.Equal("Tend the Grow Tent", HandsPromptFormat.ProductionTendPrompt("sprinkle", "Grow Tent"), "unknown kind tend prompt");
            Check.Equal("Water the Station", HandsPromptFormat.ProductionTendPrompt("water", ""), "blank station fallback");
            string[] kinds = { "water", "mist", "heat", "cool", "vent" };
            string[] stationNames = { "Grow Tent", "Shroom Chamber", "Chem Station", "Lab Oven", "Shatter Bench", "Soak Vat", "Brick Press" };
            for (int k = 0; k < kinds.Length; k++)
            {
                for (int s = 0; s < stationNames.Length; s++)
                {
                    string prompt = HandsPromptFormat.ProductionTendPrompt(kinds[k], stationNames[s]);
                    Check.True(Pill(prompt).Length <= 36, "tend pill fits (" + Pill(prompt).Length + "): " + prompt);
                }
            }

            // status lines
            Check.Equal("Grow Tent \u2014 Flower \u00B7 3/8 ticks \u00B7 78% \u00B7 Lv 1", HandsPromptFormat.ProductionStatus("Grow Tent", "Flower", 3, 8, 78, 1, false), "status example");
            Check.Equal("Grow Tent \u2014 Flower \u00B7 3/8 ticks \u00B7 78% \u00B7 Lv 1 \u00B7 Auto", HandsPromptFormat.ProductionStatus("Grow Tent", "Flower", 3, 8, 78, 1, true), "status auto suffix");
            Check.Equal("Grow Tent \u2014 Ready \u00B7 8/8 ticks \u00B7 104% \u00B7 Lv 1", HandsPromptFormat.ProductionStatus("Grow Tent", "Ready", 8, 8, 104, 1, false), "status ready");
            Check.Equal("Station \u2014 Stage \u00B7 1/1 ticks \u00B7 0% \u00B7 Lv 0", HandsPromptFormat.ProductionStatus("", "", 20, 0, -5, -2, false), "status clamps + blank fallbacks");
            Check.Equal("Grow Tent \u2014 Plant \u00B7 0/8 ticks \u00B7 100% \u00B7 Lv 0", HandsPromptFormat.ProductionStatus("Grow Tent", "Plant", -3, 8, 100, 0, false), "status negative progress clamps to 0");
            Check.Equal("Grow Tent \u2014 no slot", HandsPromptFormat.ProductionNoSlot("Grow Tent"), "no slot");
            Check.Equal("Station \u2014 no slot", HandsPromptFormat.ProductionNoSlot(""), "no slot blank fallback");
            Check.Equal("Flower", HandsPromptFormat.Capitalize("flower"), "Capitalize lower");
            Check.Equal("Flower", HandsPromptFormat.Capitalize("Flower"), "Capitalize already upper");
            Check.Equal("", HandsPromptFormat.Capitalize(""), "Capitalize empty");
            Check.Equal("", HandsPromptFormat.Capitalize(null), "Capitalize null");
        }

        // ------------------------------------------------------------------ 2. no game / unknown site / unknown line

        private static void ProductionStation_NoGame_UnknownSite_UnknownLine()
        {
            // no active game
            SetInstance(null);
            ProductionStationInteractable idle = NewStation("ashford_grow", "bud");
            Check.Equal("", idle.GetPromptText(), "no game: prompt empty");
            Check.Equal(ProductionStationAction.None, idle.CurrentAction, "no game: action None");
            Check.Equal(-1, idle.CurrentSlotIndex, "no game: slot -1");
            Check.False(idle.IsAutoStage, "no game: not auto");
            Check.Equal(0, idle.AutoLabRequired, "no game: auto lab 0");
            Check.Equal("", idle.StatusLine, "no game: status empty");
            idle.Interact();
            Check.False(idle.LastResult.success, "no game: Interact fails");
            Check.Equal("no active game", idle.LastError, "no game: LastError");
            Check.Equal(-1, idle.LastSlotIndex, "no game: LastSlotIndex -1");
            CoreResult tend = idle.Tend();
            Check.False(tend.success, "no game: Tend fails");
            Check.Equal("no active game", idle.LastError, "no game: Tend LastError");
            Check.False(idle.SetAuto(true).success, "no game: SetAuto fails");
            Check.Equal("no active game", idle.LastError, "no game: SetAuto LastError");

            // unknown line: prompt empty (no action to offer), Interact reports Core's TryStartSlot error
            GameManager gm = NewProductionGame();
            Own(gm, "ashford_grow");
            ProductionStationInteractable bogus = NewStation("ashford_grow", "cocaine");
            Check.Equal("", bogus.GetPromptText(), "unknown line: prompt empty");
            Check.Equal(ProductionStationAction.None, bogus.CurrentAction, "unknown line: action None");
            Check.Equal("Station \u2014 no slot", bogus.StatusLine, "unknown line: status uses the Station fallback");
            Check.Equal("Station", bogus.StationName, "unknown line: station name fallback");
            bogus.Interact();
            Check.False(bogus.LastResult.success, "unknown line: Interact fails");
            Check.Equal("unknown production line: 'cocaine'", bogus.LastError, "unknown line: Core error surfaces");
            Check.Equal(0, gm.ProductionSlots("ashford_grow").Count, "unknown line: no slot created");

            // unknown site: Start prompt, Core's error on Interact
            ProductionStationInteractable ghost = NewStation("nowhere", "bud");
            Check.Equal("Start the bud line", ghost.GetPromptText(), "unknown site: start prompt");
            Check.Equal(ProductionStationAction.Start, ghost.CurrentAction, "unknown site: action Start");
            Check.Equal("Grow Tent \u2014 no slot", ghost.StatusLine, "unknown site: status no slot");
            int started = 0;
            ghost.SlotStarted += i => started++;
            ghost.Interact();
            Check.Equal("unknown site: 'nowhere'", ghost.LastError, "unknown site: Core error");
            Check.Equal(-1, ghost.LastSlotIndex, "unknown site: LastSlotIndex -1");
            Check.Equal(0, started, "unknown site: SlotStarted not raised");
        }

        // ------------------------------------------------------------------ 3. start errors, slot created, cancel, override

        private static void ProductionStation_Start_Errors_SlotCreated_Cancel_Override()
        {
            GameManager gm = NewProductionGame();
            ProductionStationInteractable grow = NewStation("ashford_grow", "bud");
            Check.Equal("Grow Tent", grow.StationName, "default station name from ProductionLines.StationName(bud)");
            Check.Equal("bud", grow.LineId, "LineId");
            Check.Equal("ashford_grow", grow.SiteId, "SiteId");
            Check.Equal("", grow.TendKind, "default tendKind empty");
            Check.Equal(-1, grow.StageIndex, "default stageIndex -1");
            Check.Equal(-1, grow.StageIndexEnd, "default stageIndexEnd -1");

            // not owned
            Check.Equal("Start the bud line", grow.GetPromptText(), "unowned: start prompt");
            int startedCount = 0; int startedIndex = -9;
            grow.SlotStarted += i => { startedCount++; startedIndex = i; };
            grow.Interact();
            Check.False(grow.LastResult.success, "unowned: fails");
            Check.Equal("not owned: 'ashford_grow'", grow.LastError, "unowned: Core error");
            Check.Equal(0, startedCount, "unowned: no SlotStarted");
            Check.Equal(0, gm.ProductionSlots("ashford_grow").Count, "unowned: no slot");

            // wrong line for the site (bud station on the shroom cellar)
            Own(gm, "ashford_shroom_cellar");
            ProductionStationInteractable wrongLine = NewStation("ashford_shroom_cellar", "bud");
            wrongLine.Interact();
            Check.Equal("site 'ashford_shroom_cellar' does not run the 'bud' line", wrongLine.LastError, "wrong line error");
            Check.Equal(0, gm.ProductionSlots("ashford_shroom_cellar").Count, "wrong line: no slot");

            // owned grow: start succeeds
            Own(gm, "ashford_grow");
            grow.Interact();
            Check.True(grow.LastResult.success, "start ok");
            Check.Equal("", grow.LastError, "start: no error");
            Check.Equal(0, grow.LastSlotIndex, "start: LastSlotIndex 0");
            Check.Equal(1, startedCount, "start: SlotStarted once");
            Check.Equal(0, startedIndex, "start: SlotStarted index 0");
            Check.Equal(1, gm.ProductionSlots("ashford_grow").Count, "start: slot created");
            ProductionSlot slot = SlotOf(gm, "ashford_grow", 0);
            Check.Equal("bud", slot.lineId, "slot line bud");
            Check.Equal("herb", slot.productId, "slot default product herb");
            Check.Equal(0, slot.stage, "slot stage 0");
            Check.Equal(0, slot.progressTicks, "slot progress 0");
            Check.False(slot.ready, "slot not ready");
            Check.False(slot.autoStages, "slot autoStages false on a labless site");
            Check.Near(1f, slot.purity, 1e-6f, "slot purity 1");
            Check.Equal(50, slot.moisture, "slot moisture default 50");
            Check.Equal(50, slot.temperature, "slot temperature default 50");

            // growing, tendKind unbound: stage prompt; status line
            Check.Equal("Tend the Grow Tent", grow.GetPromptText(), "growing unbound: stage prompt");
            Check.Equal(ProductionStationAction.Stage, grow.CurrentAction, "growing unbound: action Stage");
            Check.Equal(0, grow.CurrentSlotIndex, "growing unbound: slot 0");
            Check.Equal("Grow Tent \u2014 Plant \u00b7 0/8 ticks \u00b7 100% \u00b7 Lv 0", grow.StatusLine, "status line at start");

            // stage chain starts the real minigame; prompt hidden; double Interact ignored
            grow.Interact();
            Check.True(grow.IsWorking, "Interact starts the chain");
            Check.Equal("hands_tent_plant", grow.PendingDefId, "pending def = ProductionLines.MinigameIdFor(bud, 0)");
            Check.Equal(0, grow.PendingSlotIndex, "pending slot 0");
            Check.True(MinigameDirector.IsActive, "MinigameDirector active");
            Check.Equal("hands_tent_plant", MinigameDirector.Active.Def.Id, "director runs hands_tent_plant");
            Check.Equal("", grow.GetPromptText(), "prompt hidden during the minigame");
            grow.Interact();
            Check.Equal("hands_tent_plant", MinigameDirector.Active.Def.Id, "double Interact does not restart");
            Check.True(grow.IsWorking, "still working");
            Check.False(grow.Tend().success, "Tend() no-op while a minigame runs");
            Check.Equal("minigame active", grow.LastError, "Tend() during a minigame: LastError");
            Check.Equal(50, slot.moisture, "Tend() during a minigame: moisture untouched");
            Check.False(grow.SetAuto(true).success, "SetAuto() no-op while a minigame runs");
            Check.Equal("minigame active", grow.LastError, "SetAuto() during a minigame: LastError");
            Check.False(slot.autoStages, "SetAuto() during a minigame: autoStages untouched");

            // cancel -> abort, nothing applied
            int completedCount = 0; float completedQuality = -1f;
            grow.Completed += q => { completedCount++; completedQuality = q; };
            MinigameDirector.Cancel();
            Check.False(MinigameDirector.IsActive, "director idle after cancel");
            Check.False(grow.IsWorking, "chain cleared after cancel");
            Check.Equal("aborted", grow.LastError, "cancel: LastError aborted");
            Check.False(grow.LastResult.success, "cancel: LastResult fail");
            Check.Equal(0, slot.stage, "cancel: stage unchanged");
            Check.Equal(0, slot.progressTicks, "cancel: progress unchanged");
            Check.Equal(0, completedCount, "cancel: no Completed");
            Check.Equal("Tend the Grow Tent", grow.GetPromptText(), "prompt returns after cancel");

            // foreign result (wrong DefId) -> mismatch, nothing applied
            grow.Interact();
            MinigameDirector.SubmitResult(new MinigameResult { DefId = "not_our_def", Quality = 1f, Success = true });
            Check.False(grow.IsWorking, "mismatch: chain cleared");
            Check.Equal("minigame result mismatch", grow.LastError, "mismatch: LastError");
            Check.False(grow.LastResult.success, "mismatch: LastResult fail");
            Check.Equal(0, slot.stage, "mismatch: stage unchanged");
            Check.Equal(0, completedCount, "mismatch: no Completed");

            // promptOverride replaces the action prompt
            SetField(grow, "promptOverride", "Work the Grow Tent");
            Check.Equal("Work the Grow Tent", grow.GetPromptText(), "promptOverride wins");
            SetField(grow, "promptOverride", "");
            Check.Equal("Tend the Grow Tent", grow.GetPromptText(), "empty override -> built-in copy");

            // custom stationName feeds the status line / tend prompt
            ProductionStationInteractable named = NewStation("ashford_grow", "bud", "Back Tent");
            Check.Equal("Back Tent", named.StationName, "custom stationName");
            Check.Equal("Back Tent \u2014 Plant \u00b7 0/8 ticks \u00b7 100% \u00b7 Lv 0", named.StatusLine, "status uses custom stationName");

            // default station names for the other lines
            Check.Equal("Shroom Chamber", NewStation("x", "shroom").StationName, "shroom default station name");
            Check.Equal("Elixir Bench", NewStation("x", "elixir").StationName, "elixir default station name");
            Check.Equal("Block Press", NewStation("x", "block").StationName, "block default station name");

            // no events / warnings from the cancelled + mismatched runs
            Check.Equal(0, Debug.Errors.Count, "no Debug.LogError");
        }

        // ------------------------------------------------------------------ 4. cultivation lines, real engines, harvest

        private static void ProductionStation_Cultivation_AllStages_RealEngines_Harvest()
        {
            GameManager gm = NewProductionGame();
            OwnLab(gm, "ashford_grow", 0);
            OwnLab(gm, "ashford_shroom_cellar", 0);

            string[] sites = { "ashford_grow", "ashford_shroom_cellar" };
            string[] lines = { "bud", "shroom" };
            string[] stations = { "Grow Tent", "Shroom Chamber" };
            string[] products = { "herb", "caps" };
            string[] productNames = { "Heartland Green", "Cellar Caps" };

            int stageLogTotal = 0;
            int doneLogTotal = 0;
            for (int li = 0; li < 2; li++)
            {
                string siteId = sites[li];
                string line = lines[li];
                ProductionStationInteractable st = NewStation(siteId, line, stations[li]);
                List<int> startedIdx = new List<int>();
                List<float> completedQ = new List<float>();
                List<int> harvestUnits = new List<int>();
                List<float> harvestQ = new List<float>();
                st.SlotStarted += i => startedIdx.Add(i);
                st.Completed += q => completedQ.Add(q);
                st.Harvested += (u, q) => { harvestUnits.Add(u); harvestQ.Add(q); };

                // start
                Check.Equal("Start the " + line + " line", st.GetPromptText(), line + ": start prompt");
                st.Interact();
                Check.True(st.LastResult.success, line + ": start ok");
                Check.Equal("", st.LastError, line + ": start no error");
                Check.Equal(1, startedIdx.Count, line + ": SlotStarted once");
                ProductionSlot slot = SlotOf(gm, siteId, 0);
                Check.Equal(line, slot.lineId, line + ": slot line");
                Check.Equal(products[li], slot.productId, line + ": slot default product");

                // four manual stages with the real Core minigame engines (perfect runs -> quality ~1.0)
                for (int stage = 0; stage < ProductionLines.StageCount; stage++)
                {
                    Check.Equal(stage, slot.stage, line + ": at stage " + stage);
                    GrowStage(gm, siteId, 0);
                    string expectPrompt = HandsPromptFormat.ProductionStagePrompt(line, stage);
                    Check.Equal(expectPrompt, st.GetPromptText(), line + " stage " + stage + ": stage prompt");
                    Check.Equal(ProductionStationAction.Stage, st.CurrentAction, line + " stage " + stage + ": action Stage");
                    Check.Equal(0, st.CurrentSlotIndex, line + " stage " + stage + ": slot 0");
                    Check.False(st.IsAutoStage, line + " stage " + stage + ": not auto (lab 0)");

                    st.Interact();
                    Check.True(st.IsWorking, line + " stage " + stage + ": chain started");
                    string def = ProductionLines.MinigameIdFor(line, stage);
                    Check.Equal(def, st.PendingDefId, line + " stage " + stage + ": pending def");
                    Check.Equal(def, MinigameDirector.Active.Def.Id, line + " stage " + stage + ": director def");
                    Check.Equal("", st.GetPromptText(), line + " stage " + stage + ": prompt hidden during minigame");

                    MinigameResult r = DriveActiveMinigame(true);
                    Check.True(r.Success, line + " stage " + stage + ": real engine run succeeded (quality " + r.Quality + ")");
                    Check.True(r.Quality >= 0.999f, line + " stage " + stage + ": perfect run quality ~1.0 (" + r.Quality + ")");
                    Check.False(st.IsWorking, line + " stage " + stage + ": chain finished");
                    Check.Equal("", st.LastError, line + " stage " + stage + ": no error");
                    Check.True(st.LastResult.success, line + " stage " + stage + ": TryManualStage ok");
                    Check.Equal(stage + 1, completedQ.Count, line + " stage " + stage + ": Completed raised");
                    Check.Near(1f, completedQ[completedQ.Count - 1], 0.002f, line + " stage " + stage + ": Completed quality ~1.0");
                    Check.Near(1f, st.LastStageQuality, 0.002f, line + " stage " + stage + ": LastStageQuality ~1.0");
                    Check.Equal(0, st.LastSlotIndex, line + " stage " + stage + ": LastSlotIndex 0");
                    Check.Near(1f, slot.purity, 0.01f, line + " stage " + stage + ": purity ~1.0");

                    if (stage < ProductionLines.StageCount - 1)
                    {
                        Check.Equal(stage + 1, slot.stage, line + " stage " + stage + ": advanced to " + (stage + 1));
                        Check.Equal(0, slot.progressTicks, line + " stage " + stage + ": progress reset");
                        Check.False(slot.ready, line + " stage " + stage + ": not ready yet");
                    }
                    else
                    {
                        Check.True(slot.ready, line + ": ready after stage 3");
                    }
                }

                Check.Equal(ProductionLines.StageCount, completedQ.Count, line + ": 4 Completed events");
                stageLogTotal += ProductionLines.StageCount;
                doneLogTotal += 1;
                Check.Equal(stageLogTotal, CountLog(gm, WorldEventTypes.SlotStage), line + ": 4 slot_stage events for this line");
                string lastStageCopy = LastLogSummary(gm, WorldEventTypes.SlotStage);
                Check.Equal(stations[li] + ": " + ProductionLines.StageName(line, 3) + " finished \u2014 ready to harvest (purity 100%).", lastStageCopy, line + ": Core slot_stage summary");

                // ready: harvest prompt + status line
                Check.Equal("Harvest " + productNames[li], st.GetPromptText(), line + ": harvest prompt");
                Check.Equal(ProductionStationAction.Harvest, st.CurrentAction, line + ": action Harvest");
                Check.Equal(0, st.CurrentSlotIndex, line + ": harvest slot 0");
                Check.True(st.StatusLine.StartsWith(stations[li] + " \u2014 Ready \u00B7 8/8 ticks \u00B7 100% \u00B7 Lv 0"), line + ": ready status line: " + st.StatusLine);
                Check.True(Pill(st.GetPromptText()).Length <= 36, line + ": harvest pill fits (" + Pill(st.GetPromptText()).Length + ")");

                // harvest
                st.Interact();
                Check.True(st.LastResult.success, line + ": harvest ok");
                Check.Equal("", st.LastError, line + ": harvest no error");
                Check.Equal(1, harvestUnits.Count, line + ": Harvested raised once");
                Check.Equal(4, harvestUnits[0], line + ": 4 units harvested");
                Check.Equal(4, st.LastHarvestUnits, line + ": LastHarvestUnits 4");
                Check.Near(1f, st.LastHarvestQuality, 0.01f, line + ": harvest quality ~1.0");
                Check.Near(harvestQ[0], st.LastHarvestQuality, 1e-6f, line + ": Harvested quality = LastHarvestQuality");
                Check.Equal(4, gm.BottleCountOf(products[li], 1.0f), line + ": 4 units in the carried inventory at 100%");
                BusinessState biz = gm.State.FindBusiness(siteId, out _);
                Check.Equal(1, biz.waste, line + ": business waste +1");
                Check.Equal(doneLogTotal, CountLog(gm, WorldEventTypes.SlotDone), line + ": 1 slot_done event for this line");
                Check.True(LastLogSummary(gm, WorldEventTypes.SlotDone).StartsWith("Harvested " + productNames[li] + " in Ashford: 4 units at "), line + ": Core slot_done summary: " + LastLogSummary(gm, WorldEventTypes.SlotDone));

                // slot restarted for the next cycle
                Check.Equal(0, slot.stage, line + ": reset to stage 0");
                Check.Equal(0, slot.progressTicks, line + ": reset progress 0");
                Check.False(slot.ready, line + ": reset ready false");
                Check.Near(1f, slot.purity, 1e-6f, line + ": reset purity 1");
                Check.Equal(50, slot.moisture, line + ": reset moisture 50");
                Check.Equal(50, slot.temperature, line + ": reset temperature 50");
                Check.Equal(1, slot.waste, line + ": slot waste +1");
                Check.Equal(HandsPromptFormat.ProductionStagePrompt(line, 0), st.GetPromptText(), line + ": prompt back to the growing stage prompt");
                Check.Equal(ProductionStationAction.Stage, st.CurrentAction, line + ": action Stage on the new cycle");
                Check.Equal(stations[li] + " \u2014 " + HandsPromptFormat.Capitalize(ProductionLines.StageName(line, 0)) + " \u00B7 0/8 ticks \u00B7 100% \u00B7 Lv 0", st.StatusLine, line + ": status line after harvest");
            }
            Check.Equal(0, Debug.Errors.Count, "no Debug.LogError");
        }

        // ------------------------------------------------------------------ 5. fixed-stage / range props (elixir, block)

        private static void ProductionStation_FixedStage_And_Range_Props_ElixirBlock()
        {
            GameManager gm = NewProductionGame();
            OwnLab(gm, "ashford_kitchen_lab", 0);
            OwnLab(gm, "ashford_press_room", 0);

            // ---- elixir: Chem Station (0), Lab Oven (1), Shatter Bench (2-3)
            ProductionStationInteractable chem = NewStation("ashford_kitchen_lab", "elixir", "Chem Station", 0);
            ProductionStationInteractable oven = NewStation("ashford_kitchen_lab", "elixir", "Lab Oven", 1);
            ProductionStationInteractable shatter = NewStation("ashford_kitchen_lab", "elixir", "Shatter Bench", 2, 3);
            List<float> completed = new List<float>();
            shatter.Completed += q => completed.Add(q);

            Check.Equal("Start the elixir line", chem.GetPromptText(), "elixir: chem start prompt");
            Check.Equal("Start the elixir line", oven.GetPromptText(), "elixir: oven start prompt");
            Check.Equal("Start the elixir line", shatter.GetPromptText(), "elixir: shatter start prompt");

            chem.Interact();
            Check.True(chem.LastResult.success, "elixir: start via chem station");
            ProductionSlot slot = SlotOf(gm, "ashford_kitchen_lab", 0);
            Check.Equal("elixir", slot.lineId, "elixir slot line");
            Check.Equal("elixir", slot.productId, "elixir slot product");

            Check.Equal("Cook at the Chem Station", chem.GetPromptText(), "elixir stage 0: chem prompt");
            Check.Equal(ProductionStationAction.Stage, chem.CurrentAction, "elixir stage 0: chem action");
            Check.Equal("", oven.GetPromptText(), "elixir stage 0: oven idle");
            Check.Equal("", shatter.GetPromptText(), "elixir stage 0: shatter idle");
            Check.Equal(ProductionStationAction.None, oven.CurrentAction, "elixir stage 0: oven action None");
            Check.Equal(-1, oven.CurrentSlotIndex, "elixir stage 0: oven slot -1");
            Check.Equal("Lab Oven \u2014 Mix \u00b7 0/8 ticks \u00b7 100% \u00b7 Lv 0", oven.StatusLine, "elixir stage 0: oven status shows the slot's stage");
            oven.Interact();
            Check.Equal("", oven.LastError, "elixir stage 0: oven Interact is a quiet no-op");
            Check.Equal(0, slot.stage, "elixir stage 0: oven no-op left the slot at stage 0");
            Check.False(MinigameDirector.IsActive, "elixir stage 0: oven started no minigame");

            // stage 0 -> 1 at the Chem Station
            GrowStage(gm, "ashford_kitchen_lab", 0);
            chem.Interact();
            Check.Equal("hands_chem_mix", MinigameDirector.Active.Def.Id, "elixir stage 0: hands_chem_mix");
            FinishActiveWithQuality(1.0f);
            Check.Equal("", chem.LastError, "elixir stage 0 done");
            Check.Equal(1, slot.stage, "elixir advanced to stage 1");

            Check.Equal("", chem.GetPromptText(), "elixir stage 1: chem idle");
            Check.Equal("Bake in the Lab Oven", oven.GetPromptText(), "elixir stage 1: oven prompt");
            Check.Equal("", shatter.GetPromptText(), "elixir stage 1: shatter idle");
            Check.Equal("Chem Station \u2014 Bake \u00b7 0/8 ticks \u00b7 100% \u00b7 Lv 0", chem.StatusLine, "elixir stage 1: idle chem status shows the slot's stage");

            // stage 1 -> 2 at the Lab Oven
            GrowStage(gm, "ashford_kitchen_lab", 0);
            oven.Interact();
            Check.Equal("hands_oven_bake", MinigameDirector.Active.Def.Id, "elixir stage 1: hands_oven_bake");
            FinishActiveWithQuality(1.0f);
            Check.Equal("", oven.LastError, "elixir stage 1 done");
            Check.Equal(2, slot.stage, "elixir advanced to stage 2");

            Check.Equal("", chem.GetPromptText(), "elixir stage 2: chem idle");
            Check.Equal("", oven.GetPromptText(), "elixir stage 2: oven idle");
            Check.Equal("Work the Shatter Bench", shatter.GetPromptText(), "elixir stage 2: shatter prompt");

            // stage 2 (shatter) needs a lab on the site: without it the manual stage is refused by Core
            GrowStage(gm, "ashford_kitchen_lab", 0);
            shatter.Interact();
            Check.Equal("hands_shatter_scrape", MinigameDirector.Active.Def.Id, "elixir stage 2: hands_shatter_scrape");
            FinishActiveWithQuality(1.0f);
            Check.False(shatter.LastResult.success, "elixir stage 2 without a lab: manual stage refused");
            Check.Equal("stage 'shatter' requires a lab (labLevel 1+)", shatter.LastError, "elixir stage 2 without a lab: Core error");
            Check.Equal(2, slot.stage, "elixir stage 2 without a lab: stage unchanged");
            Check.Near(1f, slot.purity, 1e-6f, "elixir stage 2 without a lab: purity unchanged");
            Check.Equal(0, completed.Count, "elixir stage 2 without a lab: no Completed");
            Check.Equal("Work the Shatter Bench", shatter.GetPromptText(), "elixir stage 2 without a lab: prompt returns");

            SetLab(gm, "ashford_kitchen_lab", 1);
            shatter.Interact();
            Check.Equal("hands_shatter_scrape", MinigameDirector.Active.Def.Id, "elixir stage 2 retry: hands_shatter_scrape");
            FinishActiveWithQuality(1.0f);
            Check.Equal("", shatter.LastError, "elixir stage 2 with lab 1: ok");
            Check.Equal(3, slot.stage, "elixir advanced to stage 3");
            Check.Equal(1, completed.Count, "elixir stage 2: Completed raised");
            Check.Equal("Work the Shatter Bench", shatter.GetPromptText(), "elixir stage 3: shatter prompt (range end 3)");
            Check.Equal(ProductionStationAction.Stage, shatter.CurrentAction, "elixir stage 3: action Stage");

            // stage 3 (pack) at the Shatter Bench -> ready
            GrowStage(gm, "ashford_kitchen_lab", 0);
            shatter.Interact();
            Check.Equal("hands_crystal_pack", MinigameDirector.Active.Def.Id, "elixir stage 3: hands_crystal_pack");
            FinishActiveWithQuality(1.0f);
            Check.Equal("", shatter.LastError, "elixir stage 3 done");
            Check.True(slot.ready, "elixir ready");
            Check.Equal(3, slot.stage, "elixir ready keeps stage 3");
            Check.Equal("Harvest House Elixir", shatter.GetPromptText(), "elixir ready: harvest prompt (station covers stage 3)");
            Check.Equal(ProductionStationAction.Harvest, shatter.CurrentAction, "elixir ready: action Harvest");
            Check.Equal("", chem.GetPromptText(), "elixir ready: chem idle");
            Check.Equal("", oven.GetPromptText(), "elixir ready: oven idle");
            Check.Equal(2, completed.Count, "elixir: 2 Completed events (stages 2 and 3)");

            int harvested = 0; float harvestQ = -1f; int harvestUnits = -1;
            shatter.Harvested += (u, q) => { harvested++; harvestUnits = u; harvestQ = q; };
            shatter.Interact();
            Check.True(shatter.LastResult.success, "elixir harvest ok");
            Check.Equal(1, harvested, "elixir harvest: Harvested once");
            Check.Equal(4, harvestUnits, "elixir harvest: 4 units");
            Check.Near(1f, harvestQ, 1e-6f, "elixir harvest: quality 1.0");
            Check.Equal(4, gm.BottleCountOf("elixir", 1.0f), "elixir harvest: 4 units in the carried inventory");
            Check.Equal(0, slot.stage, "elixir harvest: slot reset");
            Check.Equal("Cook at the Chem Station", chem.GetPromptText(), "elixir harvest: chem station offers the new cycle");

            // ---- block: Soak Vat (0), Brick Press (1-3)
            ProductionStationInteractable vat = NewStation("ashford_press_room", "block", "Soak Vat", 0);
            ProductionStationInteractable press = NewStation("ashford_press_room", "block", "Brick Press", 1, 3);
            Check.Equal("Start the block line", vat.GetPromptText(), "block: vat start prompt");
            Check.Equal("Start the block line", press.GetPromptText(), "block: press start prompt");
            vat.Interact();
            Check.True(vat.LastResult.success, "block: start via soak vat");
            ProductionSlot block = SlotOf(gm, "ashford_press_room", 0);
            Check.Equal("block", block.lineId, "block slot line");
            Check.Equal("blocks", block.productId, "block slot product");
            Check.Equal("Soak at the Vat", vat.GetPromptText(), "block stage 0: vat prompt");
            Check.Equal("", press.GetPromptText(), "block stage 0: press idle");

            GrowStage(gm, "ashford_press_room", 0);
            vat.Interact();
            Check.Equal("hands_vat_soak", MinigameDirector.Active.Def.Id, "block stage 0: hands_vat_soak");
            FinishActiveWithQuality(1.0f);
            Check.Equal(1, block.stage, "block advanced to stage 1");
            Check.Equal("", vat.GetPromptText(), "block stage 1: vat idle");
            Check.Equal("Press a Brick", press.GetPromptText(), "block stage 1: press prompt");

            string[] defs = { "hands_press_brick", "hands_block_dry", "hands_block_stamp" };
            for (int i = 0; i < defs.Length; i++)
            {
                GrowStage(gm, "ashford_press_room", 0);
                press.Interact();
                Check.Equal(defs[i], MinigameDirector.Active.Def.Id, "block stage " + (i + 1) + ": " + defs[i]);
                FinishActiveWithQuality(1.0f);
                Check.Equal("", press.LastError, "block stage " + (i + 1) + " done");
            }
            Check.True(block.ready, "block ready after stage 3");
            Check.Equal("Harvest Pressed Blocks", press.GetPromptText(), "block ready: press harvest prompt");
            Check.Equal("", vat.GetPromptText(), "block ready: vat idle (does not cover stage 3)");
            press.Interact();
            Check.True(press.LastResult.success, "block harvest ok");
            Check.Equal(4, gm.BottleCountOf("blocks", 1.0f), "block harvest: 4 units in the carried inventory");
            Check.Equal(1, gm.State.FindBusiness("ashford_press_room", out _).waste, "block harvest: business waste 1");
            Check.Equal("Soak at the Vat", vat.GetPromptText(), "block harvest: vat offers the new cycle");
            Check.Equal(0, Debug.Errors.Count, "no Debug.LogError");
        }

        // ------------------------------------------------------------------ 6. tend + quality mapping

        private static void ProductionStation_Tend_GrowingPrompt_StallRecovery_QualityMapping()
        {
            GameManager gm = NewProductionGame();
            OwnLab(gm, "ashford_grow", 0);
            OwnLab(gm, "ashford_shroom_cellar", 0);
            ProductionStationInteractable grow = NewStation("ashford_grow", "bud", null, -1, -1, TendKinds.Water);
            List<string> tendKinds = new List<string>();
            List<int> tendSlots = new List<int>();
            grow.Tended += (k, i) => { tendKinds.Add(k); tendSlots.Add(i); };
            List<float> completed = new List<float>();
            grow.Completed += q => completed.Add(q);

            // no slot yet: Start prompt, Tend() has no slot to target
            Check.Equal("Start the bud line", grow.GetPromptText(), "water station, no slot: start prompt");
            CoreResult noSlot = grow.Tend();
            Check.False(noSlot.success, "Tend() without a slot fails");
            Check.Equal("no production slot on this line", grow.LastError, "Tend() without a slot: LastError");
            Check.Equal(0, tendKinds.Count, "no Tended event without a slot");

            grow.Interact();
            Check.True(grow.LastResult.success, "start ok");
            ProductionSlot slot = SlotOf(gm, "ashford_grow", 0);

            // growing + tendKind water -> tend prompt, Interact tends (no minigame), moisture +12
            Check.Equal("Water the Grow Tent", grow.GetPromptText(), "growing: tend prompt");
            Check.Equal(ProductionStationAction.Tend, grow.CurrentAction, "growing: action Tend");
            Check.Equal(0, grow.CurrentSlotIndex, "growing: slot 0");
            Check.Equal("Grow Tent \u2014 Plant \u00b7 0/8 ticks \u00b7 100% \u00b7 Lv 0", grow.StatusLine, "growing: status line");
            grow.Interact();
            Check.True(grow.LastResult.success, "tend ok");
            Check.Equal("", grow.LastError, "tend no error");
            Check.Equal(0, grow.LastSlotIndex, "tend slot 0");
            Check.Equal(62, slot.moisture, "water: moisture 50 + 12");
            Check.Equal(50, slot.temperature, "water leaves temperature");
            Check.Equal(0, slot.progressTicks, "water does not grow the stage");
            Check.False(MinigameDirector.IsActive, "tend starts no minigame");
            Check.Equal(1, tendKinds.Count, "Tended once");
            Check.Equal("water", tendKinds[0], "Tended kind water");
            Check.Equal(0, tendSlots[0], "Tended slot 0");
            grow.Interact();
            Check.Equal(74, slot.moisture, "second water: moisture 74");
            Check.Equal(2, tendKinds.Count, "Tended twice");

            // direct Tend(kind) for every TendKinds value
            Check.True(grow.Tend(TendKinds.Heat).success, "Tend(heat) ok");
            Check.Equal(62, slot.temperature, "heat: temperature 50 + 12");
            Check.True(grow.Tend(TendKinds.Cool).success, "Tend(cool) ok");
            Check.Equal(50, slot.temperature, "cool: temperature 62 - 12");
            Check.True(grow.Tend(TendKinds.Vent).success, "Tend(vent) ok");
            Check.Equal(38, slot.temperature, "vent: temperature 50 - 12");
            Check.True(grow.Tend(TendKinds.Mist).success, "Tend(mist) ok");
            Check.Equal(86, slot.moisture, "mist: moisture 74 + 12");
            Check.Equal("mist", tendKinds[tendKinds.Count - 1], "Tended kind mist");
            grow.Tend("bogus");
            Check.Equal("unknown tend kind: 'bogus'", grow.LastError, "Tend(unknown): Core error");
            Check.False(grow.LastResult.success, "Tend(unknown): fail");
            Check.Equal(86, slot.moisture, "unknown tend kind leaves moisture");
            Check.Equal(38, slot.temperature, "unknown tend kind leaves temperature");

            // stall + recovery: below productionMoistureStallBelow 30 a tick does not grow; the station's water restarts it
            slot.moisture = 29;
            gm.AdvanceTicks(1);
            Check.Equal(28, slot.moisture, "stalled tick: moisture 28");
            Check.Equal(0, slot.progressTicks, "stalled tick: progress stays 0");
            Check.Equal("Water the Grow Tent", grow.GetPromptText(), "still growing: tend prompt");
            grow.Interact();
            Check.Equal(40, slot.moisture, "tend recovers moisture 28 -> 40");
            gm.AdvanceTicks(1);
            Check.Equal(39, slot.moisture, "recovered tick: moisture 39");
            Check.Equal(1, slot.progressTicks, "recovered tick: progress 1");

            // grow the rest of stage 0 by tending through the station whenever moisture drops low
            int guard = 0;
            while (slot.progressTicks < 8 && guard++ < 30)
            {
                if (slot.moisture <= 32) grow.Interact();
                gm.AdvanceTicks(1);
            }
            Check.Equal(8, slot.progressTicks, "stage 0 grown");
            Check.Equal("Tend the Grow Tent", grow.GetPromptText(), "grown: prompt switches from tend to the stage action");
            Check.Equal(ProductionStationAction.Stage, grow.CurrentAction, "grown: action Stage");

            // quality mapping: 0.92 -> purity 0.92
            grow.Interact();
            Check.Equal("hands_tent_plant", MinigameDirector.Active.Def.Id, "stage 0 minigame");
            FinishActiveWithQuality(0.92f);
            Check.Equal("", grow.LastError, "stage 0 quality 0.92 ok");
            Check.Equal(1, slot.stage, "stage 1");
            Check.Near(0.92f, slot.purity, 1e-4f, "purity = 1.0 * 0.92");
            Check.Near(0.92f, grow.LastStageQuality, 1e-6f, "LastStageQuality = 0.92");
            Check.Equal(1, completed.Count, "Completed #1");
            Check.Near(0.92f, completed[0], 1e-6f, "Completed(0.92)");
            Check.Equal("Water the Grow Tent", grow.GetPromptText(), "stage 1 growing: tend prompt");

            // 0.5 -> clamped to productionSlotQualityMin 0.85 -> purity 0.92 * 0.85 = 0.782
            GrowStage(gm, "ashford_grow", 0);
            grow.Interact();
            Check.Equal("hands_tent_water", MinigameDirector.Active.Def.Id, "stage 1 minigame");
            FinishActiveWithQuality(0.5f);
            Check.Equal(2, slot.stage, "stage 2");
            Check.Near(0.782f, slot.purity, 1e-4f, "purity = 0.92 * 0.85 (quality 0.5 clamped to the 0.85 floor)");
            Check.Near(0.5f, grow.LastStageQuality, 1e-6f, "LastStageQuality = raw 0.5");
            Check.Near(0.5f, completed[1], 1e-6f, "Completed(0.5)");
            Check.Equal("Grow Tent \u2014 Flower \u00B7 0/8 ticks \u00B7 78% \u00B7 Lv 0", grow.StatusLine, "status shows 78% purity");

            // stages 2 and 3 at quality 1.0 leave purity at 0.782
            GrowStage(gm, "ashford_grow", 0);
            grow.Interact();
            Check.Equal("hands_tent_trim", MinigameDirector.Active.Def.Id, "stage 2 minigame");
            FinishActiveWithQuality(1.0f);
            Check.Equal(3, slot.stage, "stage 3");
            Check.Near(0.782f, slot.purity, 1e-4f, "purity unchanged by quality 1.0");
            GrowStage(gm, "ashford_grow", 0);
            grow.Interact();
            Check.Equal("hands_tent_cure", MinigameDirector.Active.Def.Id, "stage 3 minigame");
            FinishActiveWithQuality(1.0f);
            Check.True(slot.ready, "ready");
            Check.Equal(4, completed.Count, "4 Completed events");
            Check.Equal("Harvest Heartland Green", grow.GetPromptText(), "ready: harvest prompt");
            Check.Equal("Grow Tent \u2014 Ready \u00B7 8/8 ticks \u00B7 78% \u00B7 Lv 0", grow.StatusLine, "ready status line 78%");

            grow.Interact();
            Check.True(grow.LastResult.success, "harvest ok");
            Check.Equal(4, grow.LastHarvestUnits, "harvest units 4");
            Check.Near(0.782f, grow.LastHarvestQuality, 1e-4f, "harvest quality 0.782 (purity under MaxQuality 1.2)");
            Check.Equal(4, gm.BottleCountOf("herb", 0.782f), "4 units at 78% in the carried inventory");
            Check.Equal(1, gm.State.FindBusiness("ashford_grow", out _).waste, "business waste 1");

            // unbound tendKind: growing slot offers the normal stage action; the stage chain runs and Core refuses
            ProductionStationInteractable unbound = NewStation("ashford_grow", "bud", null, -1, -1, "");
            Check.Equal("Tend the Grow Tent", unbound.GetPromptText(), "unbound growing: stage prompt");
            unbound.Interact();
            Check.Equal("hands_tent_plant", MinigameDirector.Active.Def.Id, "unbound growing: stage chain starts");
            FinishActiveWithQuality(1.0f);
            Check.False(unbound.LastResult.success, "unbound growing: Core refuses the early stage");
            Check.Equal("stage not ready yet (0/8 ticks)", unbound.LastError, "unbound growing: Core's not-ready error");
            Check.Equal(0, slot.stage, "unbound growing: stage unchanged");
            Check.Equal(4, completed.Count, "unbound station: no Completed");

            // unknown tendKind is treated as unbound (no tend prompt, stage action offered); Tend() passes Core's error
            ProductionStationInteractable typo = NewStation("ashford_grow", "bud", null, -1, -1, "sprinkle");
            Check.Equal("Tend the Grow Tent", typo.GetPromptText(), "unknown tendKind: treated as unbound");
            typo.Tend();
            Check.Equal("unknown tend kind: 'sprinkle'", typo.LastError, "unknown tendKind: Tend() reports Core's error");
            Check.False(typo.LastResult.success, "unknown tendKind: fail");
            int before = slot.moisture;
            Check.True(typo.Tend(TendKinds.Mist).success, "explicit Tend(mist) still works");
            Check.Equal(Math.Min(100, before + 12), slot.moisture, "explicit mist raised moisture by 12");

            // mist tend kind on the shroom chamber
            ProductionStationInteractable chamber = NewStation("ashford_shroom_cellar", "shroom", "Shroom Chamber", -1, -1, TendKinds.Mist);
            Check.Equal("Start the shroom line", chamber.GetPromptText(), "shroom: start prompt");
            chamber.Interact();
            ProductionSlot shroomSlot = SlotOf(gm, "ashford_shroom_cellar", 0);
            Check.Equal("Spritz the Shroom Chamber", chamber.GetPromptText(), "shroom growing: mist tend prompt");
            chamber.Interact();
            Check.Equal(62, shroomSlot.moisture, "shroom mist: moisture +12");
            Check.True(chamber.LastResult.success, "shroom mist ok");
            Check.Equal("mist", chamber.LastResult.success ? chamber.TendKind : "", "shroom tendKind mist");

            // Tend() on a station whose line has no slot at its site
            ProductionStationInteractable lonely = NewStation("ashford_shroom_cellar", "block", "Brick Press", 1, 3, TendKinds.Heat);
            Check.Equal("Start the block line", lonely.GetPromptText(), "block on a shroom site: start prompt");
            lonely.Tend();
            Check.Equal("no production slot on this line", lonely.LastError, "Tend() with no line slot: LastError");
            Check.Equal(0, Debug.Errors.Count, "no Debug.LogError");
        }

        // ------------------------------------------------------------------ 7. auto stages

        private static void ProductionStation_AutoStages_Prompt_ManualQuality_LabLadder()
        {
            GameManager gm = NewProductionGame();
            OwnLab(gm, "ashford_grow", 0);
            ProductionStationInteractable grow = NewStation("ashford_grow", "bud");
            List<float> completed = new List<float>();
            grow.Completed += q => completed.Add(q);

            grow.Interact();
            Check.True(grow.LastResult.success, "start ok (lab 0)");
            ProductionSlot slot = SlotOf(gm, "ashford_grow", 0);
            Check.False(slot.autoStages, "autoStages false on a labless site");
            GrowStage(gm, "ashford_grow", 0);
            Check.Equal(8, slot.progressTicks, "stage 0 grown (manual mode)");
            Check.Equal(0, slot.stage, "lab 0: no auto advance");
            Check.Equal("Tend the Grow Tent", grow.GetPromptText(), "lab 0 grown: stage prompt");
            Check.False(grow.IsAutoStage, "lab 0: not auto");
            Check.Equal(0, grow.AutoLabRequired, "lab 0: AutoLabRequired 0");

            // upgrade the lab + turn auto on: grown stage 0 becomes auto-capable
            SetLab(gm, "ashford_grow", 1);
            CoreResult autoOn = grow.SetAuto(true);
            Check.True(autoOn.success, "SetAuto(true) with lab 1 ok");
            Check.True(slot.autoStages, "slot.autoStages true");
            Check.Equal("Auto \u2014 lab Lv 1", grow.GetPromptText(), "auto prompt at stage 0");
            Check.True(grow.IsAutoStage, "IsAutoStage at stage 0");
            Check.Equal(1, grow.AutoLabRequired, "AutoLabRequired 1");
            Check.Equal(ProductionStationAction.Stage, grow.CurrentAction, "auto is still a Stage action");
            Check.Equal("Grow Tent \u2014 Plant \u00B7 8/8 ticks \u00B7 100% \u00B7 Lv 1 \u00B7 Auto", grow.StatusLine, "status shows Lv 1 · Auto");
            Check.True(Pill(grow.GetPromptText()).Length <= 36, "auto pill fits");

            // manual play is still allowed on an auto-capable stage: quality is the purity lever
            grow.Interact();
            Check.Equal("hands_tent_plant", MinigameDirector.Active.Def.Id, "auto-capable stage still starts the manual minigame");
            FinishActiveWithQuality(0.95f);
            Check.Equal("", grow.LastError, "manual stage on auto slot ok");
            Check.Equal(1, slot.stage, "manual stage advanced to stage 1");
            Check.Near(0.95f, slot.purity, 1e-4f, "manual quality 0.95 multiplied purity");
            Check.Equal(1, completed.Count, "Completed raised");
            Check.Near(0.95f, completed[0], 1e-6f, "Completed(0.95)");

            // stage 1 growing on an auto-capable site: prompt still shows the auto banner; status carries · Auto
            Check.Equal(0, slot.progressTicks, "stage 1 progress 0");
            Check.Equal("Auto \u2014 lab Lv 1", grow.GetPromptText(), "auto prompt while stage 1 grows");
            Check.True(grow.IsAutoStage, "stage 1 auto-capable while growing");
            Check.Equal("Grow Tent \u2014 Veg \u00B7 0/8 ticks \u00B7 95% \u00B7 Lv 1 \u00B7 Auto", grow.StatusLine, "stage 1 status");

            // the tick auto-completes stage 1 when it reaches 8 ticks (lab 1 >= AutoStageLabRequired(1) = 1)
            gm.AdvanceTicks(8);
            Check.Equal(2, slot.stage, "stage 1 auto-completed by the tick");
            Check.Equal(0, slot.progressTicks, "stage 2 progress 0 after auto");
            Check.Near(0.95f, slot.purity, 1e-4f, "auto stage leaves purity unchanged");

            // stage 2 needs lab 2: at lab 1 it is not auto -> normal stage prompt
            Check.Equal("Tend the Grow Tent", grow.GetPromptText(), "stage 2 at lab 1: stage prompt");
            Check.False(grow.IsAutoStage, "stage 2 at lab 1: not auto");
            GrowStage(gm, "ashford_grow", 0);
            Check.Equal(8, slot.progressTicks, "stage 2 grown, waiting (auto needs lab 2)");
            Check.Equal(2, slot.stage, "stage 2 not auto-advanced at lab 1");
            Check.Equal("Tend the Grow Tent", grow.GetPromptText(), "stage 2 grown at lab 1: stage prompt");
            Check.Equal("Grow Tent \u2014 Flower \u00B7 8/8 ticks \u00B7 95% \u00B7 Lv 1", grow.StatusLine, "stage 2 status at lab 1 (no Auto)");

            SetLab(gm, "ashford_grow", 2);
            Check.Equal("Auto \u2014 lab Lv 2", grow.GetPromptText(), "stage 2 at lab 2: auto prompt");
            Check.Equal(2, grow.AutoLabRequired, "stage 2 needs lab 2");
            Check.Equal("Grow Tent \u2014 Flower \u00B7 8/8 ticks \u00B7 95% \u00B7 Lv 2 \u00B7 Auto", grow.StatusLine, "stage 2 status at lab 2");
            gm.AdvanceTicks(1);
            Check.Equal(3, slot.stage, "stage 2 auto-completed (lab 2)");
            Check.Equal(0, slot.progressTicks, "stage 3 progress 0");
            Check.Near(0.95f, slot.purity, 1e-4f, "auto stage 2 leaves purity unchanged");

            // stage 3 needs lab 3
            Check.Equal("Tend the Grow Tent", grow.GetPromptText(), "stage 3 at lab 2: stage prompt");
            Check.False(grow.IsAutoStage, "stage 3 at lab 2: not auto");
            GrowStage(gm, "ashford_grow", 0);
            Check.False(slot.ready, "stage 3 grown at lab 2: not ready yet");
            Check.Equal("Tend the Grow Tent", grow.GetPromptText(), "stage 3 grown at lab 2: stage prompt");
            SetLab(gm, "ashford_grow", 3);
            Check.Equal("Auto \u2014 lab Lv 3", grow.GetPromptText(), "stage 3 at lab 3: auto prompt");
            Check.Equal(3, grow.AutoLabRequired, "stage 3 needs lab 3");
            gm.AdvanceTicks(1);
            Check.True(slot.ready, "stage 3 auto-completed (lab 3) -> ready");
            Check.Equal("Harvest Heartland Green", grow.GetPromptText(), "ready after auto stage 3");
            Check.Equal(ProductionStationAction.Harvest, grow.CurrentAction, "action Harvest");
            Check.False(grow.IsAutoStage, "ready: not an auto stage action");
            Check.Equal("Grow Tent \u2014 Ready \u00B7 8/8 ticks \u00B7 95% \u00B7 Lv 3", grow.StatusLine, "ready status after auto");

            grow.Interact();
            Check.True(grow.LastResult.success, "harvest after auto stages ok");
            Check.Near(0.95f, grow.LastHarvestQuality, 1e-4f, "harvest quality 0.95 (purity from the one manual stage)");
            Check.Equal(4, gm.BottleCountOf("herb", 0.95f), "4 units at 95% in the carried inventory");
            Check.Equal(1, gm.State.FindBusiness("ashford_grow", out _).waste, "business waste 1");

            // SetAuto(false) on a lab site: auto stops, the prompt returns to the stage prompt
            ProductionSlot slot0 = SlotOf(gm, "ashford_grow", 0);
            Check.Equal(0, slot0.stage, "slot reset to stage 0");
            CoreResult autoOff = grow.SetAuto(false);
            Check.True(autoOff.success, "SetAuto(false) ok");
            Check.False(slot0.autoStages, "autoStages false after SetAuto(false)");
            Check.Equal("Tend the Grow Tent", grow.GetPromptText(), "auto off: stage prompt while growing");
            Check.False(grow.IsAutoStage, "auto off: IsAutoStage false");
            GrowStage(gm, "ashford_grow", 0);
            Check.Equal(0, slot0.stage, "auto off: grown stage 0 does not auto-advance");
            Check.Equal("Tend the Grow Tent", grow.GetPromptText(), "auto off: grown stage prompt");
            Check.True(grow.SetAuto(true).success, "SetAuto(true) again ok");
            Check.Equal("Auto \u2014 lab Lv 1", grow.GetPromptText(), "auto back on: auto prompt");
            Check.Equal(0, slot0.stage, "auto back on: the grown stage still waits for the next tick");
            gm.AdvanceTicks(1);
            Check.Equal(1, slot0.stage, "auto back on: the next tick advances the stage");
        }

        // ------------------------------------------------------------------ 8. harvest errors

        private static void ProductionStation_Harvest_Errors_FullInventory_UnknownProduct_MaxQuality()
        {
            GameManager gm = NewProductionGame();
            OwnLab(gm, "ashford_grow", 0);
            ProductionStationInteractable grow = NewStation("ashford_grow", "bud");
            grow.Interact();
            ProductionSlot slot = SlotOf(gm, "ashford_grow", 0);

            // force a ready slot (fixture) at purity 1.05
            slot.stage = 3;
            slot.progressTicks = 8;
            slot.ready = true;
            slot.purity = 1.05f;
            Check.Equal("Harvest Heartland Green", grow.GetPromptText(), "ready: harvest prompt");
            Check.Equal("Grow Tent \u2014 Ready \u00B7 8/8 ticks \u00B7 105% \u00B7 Lv 0", grow.StatusLine, "ready status 105%");
            Check.Equal(4, grow.PreviewHarvestUnits, "preview: 4 units for the ready slot");
            Check.Near(1.05f, grow.PreviewHarvestQuality, 1e-5f, "preview: quality 1.05 (clamped purity)");

            int harvested = 0; int units = -1; float quality = -1f;
            grow.Harvested += (u, q) => { harvested++; units = u; quality = q; };

            // full carried inventory: Core refuses atomically, slot stays ready
            CoreResult fill = gm.AddProductUnits("herb", 1.0f, null, 12);
            Check.True(fill.success, "fixture filled the carried inventory to 12");
            Check.Equal(12, gm.BottleCount, "inventory full at 12");
            grow.Interact();
            Check.False(grow.LastResult.success, "full inventory: harvest refused");
            Check.Equal("bottle capacity reached (12)", grow.LastError, "full inventory: Core error");
            Check.Equal(0, harvested, "full inventory: no Harvested");
            Check.True(slot.ready, "full inventory: slot stays ready");
            Check.Equal(3, slot.stage, "full inventory: slot stage unchanged");
            Check.Near(1.05f, slot.purity, 1e-6f, "full inventory: purity unchanged");
            Check.Equal(0, gm.State.FindBusiness("ashford_grow", out _).waste, "full inventory: waste unchanged");
            Check.Equal(0, CountLog(gm, WorldEventTypes.SlotDone), "full inventory: no slot_done");
            Check.Equal("Harvest Heartland Green", grow.GetPromptText(), "full inventory: prompt unchanged");
            Check.Equal(0, grow.LastHarvestUnits, "full inventory: LastHarvestUnits unchanged (0)");
            Check.Equal(4, grow.PreviewHarvestUnits, "full inventory: preview still reports 4 units");

            // free the inventory (fixture) -> harvest succeeds
            gm.State.player.bottles.Clear();
            Check.Equal(0, gm.BottleCount, "fixture cleared the carried inventory");
            grow.Interact();
            Check.True(grow.LastResult.success, "harvest ok");
            Check.Equal("", grow.LastError, "harvest: no error");
            Check.Equal(1, harvested, "Harvested once");
            Check.Equal(4, units, "4 units");
            Check.Near(1.05f, quality, 1e-5f, "quality = purity 1.05");
            Check.Equal(4, grow.LastHarvestUnits, "LastHarvestUnits 4");
            Check.Near(1.05f, grow.LastHarvestQuality, 1e-5f, "LastHarvestQuality 1.05");
            Check.Equal(4, gm.BottleCountOf("herb", 1.05f), "4 units at 105% in the carried inventory");
            Check.Equal(1, gm.State.FindBusiness("ashford_grow", out _).waste, "business waste 1");
            Check.Equal(1, CountLog(gm, WorldEventTypes.SlotDone), "slot_done logged");
            Check.Equal("Harvested Heartland Green in Ashford: 4 units at 105%.", LastLogSummary(gm, WorldEventTypes.SlotDone), "Core slot_done summary");
            Check.False(slot.ready, "slot reset (not ready)");
            Check.Equal(0, slot.stage, "slot reset (stage 0)");
            Check.Equal(0, slot.progressTicks, "slot reset (progress 0)");
            Check.Near(1f, slot.purity, 1e-6f, "slot reset (purity 1)");
            Check.Equal(1, slot.waste, "slot waste +1");
            Check.Equal(0, grow.PreviewHarvestUnits, "preview: 0 units after the harvest (slot no longer ready)");
            Check.Equal(0f, grow.PreviewHarvestQuality, "preview: 0 quality after the harvest");

            // purity above MixCalculator.MaxQuality (1.2): harvest quality clamps to 1.2
            slot.stage = 3;
            slot.progressTicks = 8;
            slot.ready = true;
            slot.purity = 1.4f;
            grow.Interact();
            Check.True(grow.LastResult.success, "high purity harvest ok");
            Check.Near(1.2f, grow.LastHarvestQuality, 1e-5f, "harvest quality clamps to MaxQuality 1.2");
            Check.Near(1.2f, quality, 1e-5f, "Harvested quality 1.2");
            Check.Equal(4, gm.BottleCountOf("herb", 1.2f), "4 units at 120% in the carried inventory");
            Check.Equal(8, gm.BottleCount, "8 carried units total");

            // unknown product id on a ready slot: Core's error surfaces, slot stays ready
            slot.productId = "ghost";
            slot.stage = 3;
            slot.progressTicks = 8;
            slot.ready = true;
            slot.purity = 1.0f;
            Check.Equal("Harvest ghost", grow.GetPromptText(), "unknown product: harvest prompt falls back to the product id");
            grow.Interact();
            Check.False(grow.LastResult.success, "unknown product: harvest refused");
            Check.Equal("unknown product: 'ghost'", grow.LastError, "unknown product: Core error");
            Check.True(slot.ready, "unknown product: slot stays ready");
            Check.Equal(2, harvested, "unknown product: no new Harvested");
            Check.Equal(2, CountLog(gm, WorldEventTypes.SlotDone), "unknown product: no new slot_done");
            slot.productId = "herb";
            Check.Equal("Harvest Heartland Green", grow.GetPromptText(), "product restored");
            Check.Equal(0, Debug.Errors.Count, "no Debug.LogError");
        }

        // ------------------------------------------------------------------ 9. multi-slot priority + stage range selection

        private static void ProductionStation_MultiSlot_Priority_StageRange()
        {
            GameManager gm = NewProductionGame();
            OwnLab(gm, "ashford_grow", 0);
            OwnLab(gm, "ashford_kitchen_lab", 0);
            ProductionStationInteractable grow = NewStation("ashford_grow", "bud");
            List<int> harvestOrder = new List<int>();
            List<float> completed = new List<float>();
            grow.Harvested += (u, q) => harvestOrder.Add(grow.LastSlotIndex);
            grow.Completed += q => completed.Add(q);

            grow.Interact();
            Check.True(gm.TryStartSlot("ashford_grow", "bud").success, "fixture: second slot via Core");
            Check.Equal(2, gm.ProductionSlots("ashford_grow").Count, "two bud slots");
            ProductionSlot s0 = SlotOf(gm, "ashford_grow", 0);
            ProductionSlot s1 = SlotOf(gm, "ashford_grow", 1);

            // slot 0 ready, slot 1 grown -> Harvest has priority
            s0.stage = 3; s0.progressTicks = 8; s0.ready = true;
            s1.progressTicks = 8;
            Check.Equal(ProductionStationAction.Harvest, grow.CurrentAction, "ready beats stage: Harvest");
            Check.Equal(0, grow.CurrentSlotIndex, "harvest targets slot 0");
            Check.Equal("Harvest Heartland Green", grow.GetPromptText(), "harvest prompt");

            grow.Interact();
            Check.True(grow.LastResult.success, "slot 0 harvested");
            Check.Equal(0, grow.LastSlotIndex, "hist: harvested slot 0");
            Check.Equal(1, harvestOrder.Count, "one harvest");
            Check.Equal(0, harvestOrder[0], "harvested slot index 0");
            Check.Equal(0, s0.stage, "slot 0 reset to stage 0");
            Check.Equal(0, s0.progressTicks, "slot 0 progress 0");
            Check.Equal(8, s1.progressTicks, "slot 1 untouched");

            // slot 0 growing (stage 0), slot 1 grown (stage 0) -> Stage has priority, lowest grown index = 1
            Check.Equal(ProductionStationAction.Stage, grow.CurrentAction, "grown slot 1: Stage");
            Check.Equal(1, grow.CurrentSlotIndex, "stage targets slot 1");
            grow.Interact();
            Check.True(grow.IsWorking, "chain started for slot 1");
            Check.Equal(1, grow.PendingSlotIndex, "pending slot 1");
            Check.Equal("hands_tent_plant", MinigameDirector.Active.Def.Id, "slot 1 minigame hands_tent_plant");
            FinishActiveWithQuality(1.0f);
            Check.Equal("", grow.LastError, "slot 1 stage ok");
            Check.Equal(1, grow.LastSlotIndex, "LastSlotIndex 1");
            Check.Equal(1, s1.stage, "slot 1 advanced to stage 1");
            Check.Equal(0, s1.progressTicks, "slot 1 progress reset");
            Check.Equal(0, s0.stage, "slot 0 still stage 0");
            Check.Equal(0, s0.progressTicks, "slot 0 progress still 0");
            Check.Equal(1, completed.Count, "one Completed");
            Check.Near(1f, completed[0], 1e-6f, "Completed(1.0)");

            // both slots growing, unbound tendKind -> lowest index (0)
            Check.Equal(ProductionStationAction.Stage, grow.CurrentAction, "both growing (unbound): Stage");
            Check.Equal(0, grow.CurrentSlotIndex, "both growing: lowest index 0");

            // a water-configured station tends the lowest growing slot
            ProductionStationInteractable water = NewStation("ashford_grow", "bud", null, -1, -1, TendKinds.Water);
            Check.Equal(ProductionStationAction.Tend, water.CurrentAction, "water station: Tend");
            Check.Equal(0, water.CurrentSlotIndex, "water targets slot 0");
            water.Interact();
            Check.True(water.LastResult.success, "water slot 0 ok");
            Check.Equal(62, s0.moisture, "slot 0 watered (50 -> 62)");
            Check.Equal(50, s1.moisture, "slot 1 untouched");

            // fixed-stage station skips the slots outside its stage range
            s0.moisture = 50;
            s1.stage = 1;
            s1.progressTicks = 0;
            // slot 0 at stage 0, slot 1 at stage 1: a stage-1 station targets slot 1 only
            ProductionStationInteractable stage1 = NewStation("ashford_grow", "bud", null, 1);
            Check.Equal(ProductionStationAction.Stage, stage1.CurrentAction, "fixed stage 1: Stage on slot 1");
            Check.Equal(1, stage1.CurrentSlotIndex, "fixed stage 1: slot 1");
            GrowStage(gm, "ashford_grow", 1);
            Check.Equal(8, s1.progressTicks, "slot 1 grown at stage 1");
            stage1.Interact();
            Check.Equal("hands_tent_water", MinigameDirector.Active.Def.Id, "fixed stage 1 minigame = hands_tent_water");
            Check.Equal(1, stage1.PendingSlotIndex, "fixed stage 1 pending slot 1");
            MinigameDirector.Cancel();
            Check.Equal("aborted", stage1.LastError, "cancel during fixed-stage chain");
            Check.Equal(1, s1.stage, "slot 1 still stage 1 after cancel");

            // elixir: slot 0 at stage 1, slot 1 at stage 0 grown -> Chem Station (stage 0) picks slot 1
            Check.True(gm.TryStartSlot("ashford_kitchen_lab", "elixir").success, "elixir slot 0");
            Check.True(gm.TryStartSlot("ashford_kitchen_lab", "elixir").success, "elixir slot 1");
            ProductionSlot e0 = SlotOf(gm, "ashford_kitchen_lab", 0);
            ProductionSlot e1 = SlotOf(gm, "ashford_kitchen_lab", 1);
            e0.stage = 1;
            e1.stage = 0;
            e1.progressTicks = 8;
            ProductionStationInteractable chem = NewStation("ashford_kitchen_lab", "elixir", "Chem Station", 0);
            Check.Equal(ProductionStationAction.Stage, chem.CurrentAction, "chem: Stage");
            Check.Equal(1, chem.CurrentSlotIndex, "chem picks slot 1 (slot 0 is stage 1)");
            chem.Interact();
            Check.Equal("hands_chem_mix", MinigameDirector.Active.Def.Id, "chem starts hands_chem_mix for slot 1");
            Check.Equal(1, chem.PendingSlotIndex, "chem pending slot 1");
            FinishActiveWithQuality(1.0f);
            Check.Equal(1, chem.LastSlotIndex, "chem LastSlotIndex 1");
            Check.Equal(1, e1.stage, "elixir slot 1 advanced to stage 1");
            Check.Equal(1, e0.stage, "elixir slot 0 unchanged");
            Check.Equal(0, e0.progressTicks, "elixir slot 0 progress unchanged");

            // now both elixir slots sit at stage 1: the Lab Oven (stage 1) takes the lowest index (0), growing -> chain refused by Core
            ProductionStationInteractable oven = NewStation("ashford_kitchen_lab", "elixir", "Lab Oven", 1);
            Check.Equal(ProductionStationAction.Stage, oven.CurrentAction, "oven: Stage");
            Check.Equal(0, oven.CurrentSlotIndex, "oven picks slot 0 (lowest index)");
            oven.Interact();
            Check.Equal("hands_oven_bake", MinigameDirector.Active.Def.Id, "oven starts hands_oven_bake");
            MinigameDirector.Cancel();
            Check.Equal("aborted", oven.LastError, "oven cancel");
            Check.Equal(1, e0.stage, "e0 untouched by the aborted chain");
            Check.Equal(1, e1.stage, "e1 untouched by the aborted chain");

            // status line for a fixed-stage station with no matching slot: uses the first line slot
            Check.True(chem.StatusLine.StartsWith("Chem Station \u2014 Bake \u00B7 "), "chem status shows the first line slot when idle: " + chem.StatusLine);
            Check.Equal("", chem.GetPromptText(), "chem idle at stage 1 slots");
            Check.Equal(0, Debug.Errors.Count, "no Debug.LogError");
        }

        // ------------------------------------------------------------------ 10. static source guards

        private static void ProductionStation_Static_SourceGuards()
        {
            string src = ReadSource("Gameplay/Interactables/Hands/ProductionStationInteractable.cs");
            string formatSrc = ReadSource("Gameplay/Economy/HandsPromptFormat.cs");
            string code = string.Join("\n", Array.FindAll(src.Split('\n'), line => !line.TrimStart().StartsWith("//")));

            // attribute + interface contract like the other Hands interactables
            Check.True(src.Contains("[DisallowMultipleComponent]") && src.Contains("[RequireComponent(typeof(BoxCollider))]"), "attributes present");
            Check.True(src.Contains("ProductionStationInteractable : MonoBehaviour, IInteractable"), "implements IInteractable");
            Check.True(src.Contains("public string GetPromptText()") && src.Contains("public void Interact()"), "GetPromptText + Interact");
            Check.True(src.Contains("public CoreResult Tend()") && src.Contains("public CoreResult Tend(string kind)") && src.Contains("public CoreResult SetAuto(bool enabled)"), "public Tend / Tend(kind) / SetAuto");
            Check.True(src.Contains("public event Action<int> SlotStarted") && src.Contains("public event Action<float> Completed") && src.Contains("public event Action<int, float> Harvested") && src.Contains("public event Action<string, int> Tended"), "events present");

            // every state change goes through a GameManager slot verb
            Check.True(src.Contains("gm.TryStartSlot(siteId, line)"), "Start via TryStartSlot");
            Check.True(src.Contains("gm.TryManualStage(siteId, slotIndex, quality01)"), "Stage via TryManualStage");
            Check.True(src.Contains("gm.TryTendSlot(siteId, slotIndex, kind)"), "Tend via TryTendSlot");
            Check.True(src.Contains("gm.TryHarvestSlot(siteId, slotIndex)"), "Harvest via TryHarvestSlot");
            Check.True(src.Contains("gm.TrySetSlotAuto(siteId, slotIndex, enabled)"), "SetAuto via TrySetSlotAuto");
            Check.True(src.Contains("gm.ProductionSlots(siteId)"), "reads the live slot list via ProductionSlots");
            Check.True(src.Contains("ProductionLines.MinigameIdFor(slot.lineId, slot.stage)"), "stage minigame id from ProductionLines");
            Check.True(src.Contains("ProductionLines.StageName(") && src.Contains("ProductionLines.StationName("), "reads stage / station names from ProductionLines");

            // minigame chain wiring
            Check.True(src.Contains("MinigameDirector.TryBegin(defId, SeedFor(gm))"), "minigame via MinigameDirector.TryBegin");
            Check.True(src.Contains("MinigameDirector.Finished += OnMinigameFinished") && src.Contains("MinigameDirector.Finished -= OnMinigameFinished"), "subscribes/unsubscribes Finished");
            Check.True(src.Contains("if (MinigameDirector.IsActive) return \"\";") && src.Contains("if (MinigameDirector.IsActive) return;"), "prompt/Interact gated by MinigameDirector.IsActive");
            Check.True(src.Contains("result.Cancelled") && src.Contains("result.DefId"), "handles cancelled + foreign results");
            Check.True(src.Contains("Mathf.Clamp01(result.Quality)"), "clamps result quality to 0..1");

            // prompts come from HandsPromptFormat (no inline prompt copy except status/error words)
            Check.True(src.Contains("HandsPromptFormat.ProductionStartPrompt(") && src.Contains("HandsPromptFormat.ProductionTendPrompt(") && src.Contains("HandsPromptFormat.ProductionStagePrompt(") && src.Contains("HandsPromptFormat.ProductionHarvestPrompt(") && src.Contains("HandsPromptFormat.ProductionAutoPrompt(") && src.Contains("HandsPromptFormat.ProductionStatus(") && src.Contains("HandsPromptFormat.ProductionNoSlot("), "all copy routed through HandsPromptFormat");
            Check.False(code.Contains("\"Tend the Grow") || code.Contains("\"Harvest "), "no hardcoded prompt copy in the component");

            // never writes state directly, no dice / clocks, no direct product / money edits
            string[] forbidden = { "dirtyCash", "cleanCash", "AddDirtyCash", "AddCleanCash", "AddBottle", "AddProductUnits", "AddProductUnits(", ".waste =", ".care =", ".purity =", ".stage =", ".progressTicks =", ".ready =", ".moisture =", ".temperature =", ".productId =", ".autoStages =", "productionSlots.Add", "productionSlots.Remove", "System.Random", "DateTime", "Guid", "Random." };
            for (int i = 0; i < forbidden.Length; i++)
            {
                Check.False(code.Contains(forbidden[i]), "ProductionStationInteractable code must not contain '" + forbidden[i] + "'");
            }
            Check.False(code.Contains("CultivationRules.Tend(") || code.Contains("CultivationRules.ApplyManualStage(") || code.Contains("CookRules.ApplyManualStage("), "no rule mutation called directly - only the GameManager verbs (+ read-only HarvestPreview)");

            // HandsPromptFormat stays pure BCL and carries the new production copy
            Check.True(formatSrc.StartsWith("using System;\nusing System.Globalization;\n"), "HandsPromptFormat still uses only System + System.Globalization");
            string formatCode = string.Join("\n", Array.FindAll(formatSrc.Split('\n'), line => !line.TrimStart().StartsWith("//")));
            Check.False(formatCode.Contains("UnityEngine"), "HandsPromptFormat code has no UnityEngine");
            Check.False(formatCode.Contains("Underlord.Core"), "HandsPromptFormat code has no Core dependency");
            Check.False(formatSrc.Contains("using Underlord.Gameplay.WorldUI"), "HandsPromptFormat does not depend on WorldUI at runtime");
            Check.True(formatSrc.Contains("ProductionStagePrompt(") && formatSrc.Contains("ProductionTendPrompt(") && formatSrc.Contains("ProductionStatus(") && formatSrc.Contains("ProductionAutoPrompt("), "HandsPromptFormat production helpers present");
        }
    }
}
