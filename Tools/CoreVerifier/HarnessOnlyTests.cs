// Harness-only tests: these use System.Text.Json as a stand-in for Unity's JsonUtility so the
// save/dialogue DATA SHAPES can be exercised on plain .NET. They are NOT compiled into Unity
// (the project lives outside Assets/). Production uses JsonUtilitySerializer (unverified here).
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using NUnit.Framework;
using Underlord.Core;
using Underlord.Core.Tests;

namespace Underlord.Core.Verifier.Tests
{
    /// <summary>System.Text.Json proxy serializer (public fields only) to mirror JsonUtility's field-based model.</summary>
    public sealed class SystemTextJsonSaveSerializer : ISaveSerializer
    {
        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions { IncludeFields = true, WriteIndented = false };

        public string Serialize(WorldState state)
        {
            return JsonSerializer.Serialize(state, Options);
        }

        public WorldState Deserialize(string text)
        {
            return JsonSerializer.Deserialize<WorldState>(text, Options);
        }
    }

    [TestFixture]
    public class HarnessOnlyTests
    {
        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions { IncludeFields = true, WriteIndented = false };

        private static string FindDirectory(string relativePath)
        {
            string[] roots = { AppContext.BaseDirectory, Directory.GetCurrentDirectory() };
            for (int r = 0; r < roots.Length; r++)
            {
                string dir = roots[r];
                for (int depth = 0; depth < 12 && !string.IsNullOrEmpty(dir); depth++)
                {
                    string candidate = Path.Combine(dir, relativePath);
                    if (Directory.Exists(candidate)) return candidate;
                    DirectoryInfo parent = Directory.GetParent(dir);
                    if (parent == null) break;
                    dir = parent.FullName;
                }
            }
            return null;
        }

        private static Dictionary<string, DialogueTree> LoadAuthoredTrees()
        {
            string dir = FindDirectory(Path.Combine("Assets", "_Project", "Data", "Dialogue"));
            Assert.IsNotNull(dir, "could not locate Assets/_Project/Data/Dialogue");
            Dictionary<string, DialogueTree> trees = new Dictionary<string, DialogueTree>();
            string[] files = Directory.GetFiles(dir, "*.json");
            Assert.IsTrue(files.Length >= 2, "expected at least 2 authored dialogue files, found " + files.Length);
            for (int i = 0; i < files.Length; i++)
            {
                string json = File.ReadAllText(files[i]);
                DialogueTree tree = JsonSerializer.Deserialize<DialogueTree>(json, Options);
                Assert.IsNotNull(tree, "failed to parse " + Path.GetFileName(files[i]));
                trees[tree.treeId] = tree;
            }
            return trees;
        }

        [Test]
        public void HarnessSelfCheck_AssertPassAbortsTheTestAsPass()
        {
            // If the shim's Assert.Pass were a silent no-op, the Assert.Fail below would run and
            // this test would fail. With SuccessException semantics it passes here and in NUnit.
            NUnit.Framework.Assert.Pass("intentional Assert.Pass self-check");
            NUnit.Framework.Assert.Fail("unreachable: Assert.Pass must abort the test");
        }

        // ------------------------------------------------------------------ JSON proxy round-trip & determinism

        [Test]
        public void JsonProxy_RoundTrip_FreshState_DeepEqual()
        {
            GameManager gm = Slice.NewGame();
            string json1 = JsonSerializer.Serialize(gm.State, Options);
            WorldState back = JsonSerializer.Deserialize<WorldState>(json1, Options);
            Assert.IsNotNull(back);
            string json2 = JsonSerializer.Serialize(back, Options);
            Assert.AreEqual(json1, json2);
            Assert.AreEqual(StateSnapshot.Dump(gm.State), StateSnapshot.Dump(back));
        }

        [Test]
        public void JsonProxy_RoundTrip_PlayedState_DeepEqual()
        {
            GameManager gm = Slice.NewGame();
            gm.AddDirtyCash(300);
            gm.AddCleanCash(25); // clean $75 kept alongside so both cash fields round-trip non-trivially
            CoreResult bought = gm.TryBuyBusiness(Slice.SpurAshford); // $300 dirty only
            Assert.IsTrue(bought.success, bought.error);
            gm.TryRecruitWorker(Slice.Darlene);
            gm.Sell(new MixedBatch(Slice.ProductBourbon, new[] { "hot_sauce", "pickle_juice" }, 1.0f));
            gm.AdvanceTicks(20);
            gm.AddHeat(Slice.Ashford, 17);
            Assert.IsTrue(gm.AddIngredient("hot_sauce", 2).success);
            Assert.IsTrue(gm.AddIngredient("energy_drink", 1).success);
            gm.State.lastSimUtc = 1000;
            int caughtUp = gm.ApplyOfflineCatchUp(1095); // 95 s -> 9 ticks, 5 s partial discarded
            Assert.AreEqual(9, caughtUp);
            gm.AddXp(85);
            gm.State.log.Add(new WorldEvent(999, Slice.Ashford, WorldEventTypes.CopStop, "cop", OwnerIds.Player, "synthetic $.5\n\"quoted\" \\ line"));

            string json = JsonSerializer.Serialize(gm.State, Options);
            WorldState back = JsonSerializer.Deserialize<WorldState>(json, Options);
            Assert.IsNotNull(back);

            // Migration/normalisation on a current-version clone must not change anything.
            SaveMigration.Migrate(back);

            Assert.AreEqual(StateSnapshot.Dump(gm.State), StateSnapshot.Dump(back));
            Assert.AreEqual(json, JsonSerializer.Serialize(back, Options));
            Assert.IsTrue(json.Contains("\"schemaVersion\":13"), "schemaVersion must be written from the first save");
            Assert.IsTrue(json.Contains("\"tickIndex\":"), "tickIndex field missing from JSON");
            Assert.IsTrue(json.Contains("\"lastSimUtc\":"), "lastSimUtc field missing from JSON");
            Assert.IsTrue(json.Contains("\"underlings\":["), "underlings list missing from JSON (must serialise as a list, not an object)");
            Assert.IsFalse(json.Contains("\"underlings\":{"), "underlings serialised as an object");
            Assert.IsTrue(json.Contains("\"ingredients\":[{\"ingredientId\":\"hot_sauce\",\"count\":2}"), "ingredients list missing from JSON");
        }

        [Test]
        public void JsonProxy_RoundTrip_DarleneCrateAndBottleInventory_DeepEqual()
        {
            GameManager gm = Slice.NewGame();
            Assert.IsTrue(gm.TryRecruitWorker(Slice.Darlene).success);
            Assert.IsTrue(gm.TryBuyBusiness(Slice.HqAshford, 0).success);
            Assert.IsTrue(gm.TryBuyBusiness(Slice.SpurAshford, 0).success);
            Assert.IsTrue(gm.TryBuyBusiness(Slice.DinerAshford, 0).success);
            Assert.IsTrue(gm.TryAssignUnderling(Slice.Darlene, Slice.Ashford).success);

            gm.AdvanceTicks(17 + 24); // tick 48: Darlene deposited 8 plain bottles in the Ashford crate
            Assert.AreEqual(8, gm.CrateBottleCount(Slice.Ashford));
            Assert.AreEqual(8, gm.CollectCrate(Slice.Ashford));
            // A player-mixed bottle keeps its recipe in the inventory: [100 x8 plain, 80 x1 with hot_sauce + chili_honey].
            Assert.IsTrue(gm.AddBottle(new MixedBatch(Slice.ProductBourbon, new[] { "hot_sauce", "chili_honey" }, 0.8f)).success);
            gm.AdvanceTicks(24); // tick 72: crate gets 4 plain bottles more
            Assert.AreEqual(4, gm.CrateBottleCount(Slice.Ashford));
            Assert.AreEqual(9, gm.BottleCount);

            string json = JsonSerializer.Serialize(gm.State, Options);
            Assert.IsTrue(json.Contains("\"bottles\":["), "bottles list missing from System.Text.Json output");
            Assert.IsTrue(json.Contains("\"crate\":["), "crate list missing from System.Text.Json output");
            Assert.IsTrue(json.Contains("\"qualityPercent\":80"), "qualityPercent 80 missing from JSON");
            Assert.IsTrue(json.Contains("\"qualityPercent\":100"), "qualityPercent 100 missing from JSON");
            Assert.IsTrue(json.Contains("\"ingredientIds\":[\"hot_sauce\",\"chili_honey\"]"), "recipe ingredientIds missing from JSON (addition order preserved)");
            Assert.IsTrue(json.Contains("\"ingredientIds\":[],"), "plain Darlene bottle must serialise an empty ingredientIds list");
            Assert.IsFalse(json.Contains("\"bottles\":null"), "bottles must not serialise as null");

            WorldState back = JsonSerializer.Deserialize<WorldState>(json, Options);
            Assert.IsNotNull(back);
            SaveMigration.Migrate(back);
            Assert.AreEqual(StateSnapshot.Dump(gm.State), StateSnapshot.Dump(back));
            Assert.AreEqual(json, JsonSerializer.Serialize(back, Options));
            Assert.AreEqual(2, back.player.bottles.Count);
            Assert.AreEqual(8, back.player.bottles[0].count);
            Assert.AreEqual(100, back.player.bottles[0].qualityPercent);
            Assert.AreEqual(0, back.player.bottles[0].ingredientIds.Count);
            Assert.AreEqual(80, back.player.bottles[1].qualityPercent);
            Assert.AreEqual(2, back.player.bottles[1].ingredientIds.Count);
            Assert.AreEqual("hot_sauce", back.player.bottles[1].ingredientIds[0]); // addition order preserved (was poured hot_sauce, then chili_honey)
            Assert.AreEqual("chili_honey", back.player.bottles[1].ingredientIds[1]);
            Assert.AreEqual(4, back.FindCity(Slice.Ashford).crate[0].count);
            // The restored bottle still yields the original MixedBatch recipe for Sell.
            MixedBatch restored = back.player.bottles[1].ToMixedBatch();
            Assert.AreEqual(0.8f, restored.quality);
            Assert.AreEqual(2, restored.ingredientIds.Count);
        }

        [Test]
        public void JsonProxy_RoundTrip_WonOutcome_DeepEqual()
        {
            GameManager gm = Slice.NewGame();
            gm.AddCleanCash(950);
            gm.AdvanceTicks(159); // -> tick 166: tribute paid -> Won
            Assert.AreEqual(RunOutcomes.Won, gm.State.player.runOutcome);

            string json = JsonSerializer.Serialize(gm.State, Options);
            Assert.IsTrue(json.Contains("\"runOutcome\":\"Won\""), "runOutcome missing from System.Text.Json output");
            using (JsonDocument doc = JsonDocument.Parse(json))
            {
                // Read the reason as a JSON string value (System.Text.Json escapes the em dash as \u2014 in raw text).
                Assert.AreEqual(RunStateRules.WinReasonTribute, doc.RootElement.GetProperty("player").GetProperty("runOutcomeReason").GetString());
            }

            WorldState back = JsonSerializer.Deserialize<WorldState>(json, Options);
            Assert.IsNotNull(back);
            SaveMigration.Migrate(back);
            Assert.AreEqual(StateSnapshot.Dump(gm.State), StateSnapshot.Dump(back));
            Assert.AreEqual(json, JsonSerializer.Serialize(back, Options));
            Assert.AreEqual(RunOutcomes.Won, back.player.runOutcome);
            Assert.AreEqual(RunStateRules.WinReasonTribute, back.player.runOutcomeReason);
        }

        [Test]
        public void JsonProxy_SaveSystem_RoundTripAndMigration_ThroughRealJsonText()
        {
            MemorySaveStore store = new MemorySaveStore();
            SaveSystem saves = new SaveSystem(new SystemTextJsonSaveSerializer(), store);
            GameManager gm = Slice.NewGame();
            gm.AddDirtyCash(100);
            gm.AdvanceTicks(5);
            Assert.IsTrue(saves.Save(gm.State), saves.LastError);

            SaveLoadResult loaded = saves.Load();
            Assert.IsTrue(loaded.success, loaded.error);
            Assert.IsFalse(loaded.migrated);
            Assert.AreEqual(13, loaded.fromSchemaVersion);
            Assert.AreEqual(StateSnapshot.Dump(gm.State), StateSnapshot.Dump(loaded.state));

            // Rewrite the stored JSON as a legacy v0 save -> SaveSystem must migrate it to v1.
            string legacy = store.Slots[SaveSystem.DefaultSlot].Replace("\"schemaVersion\":13", "\"schemaVersion\":0");
            Assert.IsTrue(legacy.Contains("\"schemaVersion\":0"), "test setup: schemaVersion replacement failed");
            store.Slots[SaveSystem.DefaultSlot] = legacy;
            SaveLoadResult migrated = saves.Load();
            Assert.IsTrue(migrated.success, migrated.error);
            Assert.IsTrue(migrated.migrated);
            Assert.AreEqual(0, migrated.fromSchemaVersion);
            Assert.AreEqual(13, migrated.toSchemaVersion);
            Assert.AreEqual(13, migrated.state.schemaVersion);
            Assert.AreEqual(StateSnapshot.Dump(gm.State), StateSnapshot.Dump(migrated.state));
        }

        [Test]
        public void JsonDeterminism_TwoFreshWorlds_1000Ticks_JsonEqual()
        {
            WorldState a = GameManager.CreateNewState(Slice.NewConfig(), Slice.BuildCatalog());
            WorldState b = GameManager.CreateNewState(Slice.NewConfig(), Slice.BuildCatalog());
            BalanceConfig cfg = Slice.NewConfig();
            WorldCatalog catalog = Slice.BuildCatalog();
            for (int i = 1; i <= 1000; i++)
            {
                WorldSimulator.Tick(a, cfg, 7 + i, catalog);
                WorldSimulator.Tick(b, cfg, 7 + i, catalog);
            }
            string jsonA = JsonSerializer.Serialize(a, Options);
            string jsonB = JsonSerializer.Serialize(b, Options);
            Assert.AreEqual(jsonA, jsonB);
            Assert.IsTrue(a.log.Count > 0, "expected rival events in the log after 1000 ticks");
            Assert.IsTrue(a.log.Count <= cfg.maxEventLogEntries, "log exceeded 50 entries: " + a.log.Count);
        }

        [Test]
        public void JsonDeterminism_SameTickReRunOnClonedState_JsonEqual()
        {
            WorldState original = GameManager.CreateNewState(Slice.NewConfig(), Slice.BuildCatalog());
            BalanceConfig cfg = Slice.NewConfig();
            WorldCatalog catalog = Slice.BuildCatalog();
            for (int i = 1; i <= 40; i++) WorldSimulator.Tick(original, cfg, 7 + i, catalog);

            string json = JsonSerializer.Serialize(original, Options);
            WorldState cloneA = JsonSerializer.Deserialize<WorldState>(json, Options);
            WorldState cloneB = JsonSerializer.Deserialize<WorldState>(json, Options);
            WorldSimulator.Tick(cloneA, cfg, 48, catalog);
            WorldSimulator.Tick(cloneB, cfg, 48, catalog);
            Assert.AreEqual(JsonSerializer.Serialize(cloneA, Options), JsonSerializer.Serialize(cloneB, Options));
        }

        // ------------------------------------------------------------------ dialogue JSON contract

        [Test]
        public void DialogueTree_SerializedKeys_MatchAuthoredJsonContract()
        {
            DialogueTree tree = new DialogueTree { treeId = "t" };
            DialogueNode node = new DialogueNode { id = "n", speaker = "S", text = "hi" };
            node.options.Add(new DialogueOption { text = "go", requiresRespect = 1, cashDelta = -2, respectDelta = 3, heatDelta = 4, action = "End", nextId = "x" });
            tree.nodes.Add(node);

            string json = JsonSerializer.Serialize(tree, Options);
            using (JsonDocument doc = JsonDocument.Parse(json))
            {
                JsonElement root = doc.RootElement;
                Assert.AreEqual("t", root.GetProperty("treeId").GetString());
                JsonElement n = root.GetProperty("nodes")[0];
                Assert.AreEqual("n", n.GetProperty("id").GetString());
                Assert.AreEqual("S", n.GetProperty("speaker").GetString());
                Assert.AreEqual("hi", n.GetProperty("text").GetString());
                JsonElement o = n.GetProperty("options")[0];
                Assert.AreEqual("go", o.GetProperty("text").GetString());
                Assert.AreEqual(1, o.GetProperty("requiresRespect").GetInt32());
                Assert.AreEqual(-2, o.GetProperty("cashDelta").GetInt32());
                Assert.AreEqual(3, o.GetProperty("respectDelta").GetInt32());
                Assert.AreEqual(4, o.GetProperty("heatDelta").GetInt32());
                Assert.AreEqual("End", o.GetProperty("action").GetString());
                Assert.AreEqual("x", o.GetProperty("nextId").GetString());
            }
        }

        [Test]
        public void DialogueJson_AuthoredFiles_MatchContract()
        {
            Dictionary<string, DialogueTree> trees = LoadAuthoredTrees();
            Assert.IsTrue(trees.ContainsKey("recruit_darlene"), "recruit_darlene tree not found");
            Assert.IsTrue(trees.ContainsKey("buy_the_spur"), "buy_the_spur tree not found");

            foreach (KeyValuePair<string, DialogueTree> pair in trees)
            {
                DialogueTree tree = pair.Value;
                Assert.IsTrue(!string.IsNullOrEmpty(tree.treeId));
                Assert.IsTrue(tree.nodes != null && tree.nodes.Count > 0, tree.treeId + " has no nodes");
                for (int n = 0; n < tree.nodes.Count; n++)
                {
                    DialogueNode node = tree.nodes[n];
                    Assert.IsTrue(!string.IsNullOrEmpty(node.id), tree.treeId + " has a node without id");
                    Assert.IsTrue(node.options != null && node.options.Count > 0, tree.treeId + "." + node.id + " has no options");
                    for (int o = 0; o < node.options.Count; o++)
                    {
                        DialogueOption opt = node.options[o];
                        DialogueAction action;
                        Assert.IsTrue(DialogueActions.TryParse(opt.action, out action), tree.treeId + "." + node.id + "[" + o + "] unknown action '" + opt.action + "'");
                        if (action == DialogueAction.End)
                        {
                            Assert.AreEqual("", opt.nextId ?? "", tree.treeId + "." + node.id + "[" + o + "] End option must have empty nextId");
                        }
                        else
                        {
                            Assert.IsNotNull(tree.FindNode(opt.nextId), tree.treeId + "." + node.id + "[" + o + "] nextId '" + opt.nextId + "' does not exist");
                        }
                    }
                }
            }
        }

        [Test]
        public void DialogueRunner_DrivesAuthoredJson_ThroughGameManager()
        {
            Dictionary<string, DialogueTree> trees = LoadAuthoredTrees();

            WorldCatalog catalog = Slice.BuildCatalog();
            catalog.dialogueTrees.Clear();
            catalog.dialogueTrees.Add(trees["recruit_darlene"]);
            catalog.dialogueTrees.Add(trees["buy_the_spur"]);

            GameManager gm = Slice.NewGame(null, catalog);

            // ---- Recruit Darlene: start -> offer -> Cut Them In ($100, RecruitWorker)
            DialogueTree recruit = trees["recruit_darlene"];
            DialogueResult opener = gm.ApplyDialogueOption(recruit.FindNode("start").options[0]);
            Assert.IsTrue(opener.success, opener.error);
            Assert.AreEqual("offer", opener.nextId);

            DialogueNode offer = recruit.FindNode("offer");
            DialogueOption charm = null, cutIn = null, intimidate = null;
            for (int i = 0; i < offer.options.Count; i++)
            {
                DialogueAction action;
                offer.options[i].TryGetAction(out action);
                if (action == DialogueAction.RecruitWorker && offer.options[i].requiresRespect > 0) charm = offer.options[i];
                if (action == DialogueAction.RecruitWorker && offer.options[i].requiresRespect == 0) cutIn = offer.options[i];
                if (action == DialogueAction.None && offer.options[i].heatDelta > 0) intimidate = offer.options[i];
            }
            Assert.IsNotNull(charm, "recruit_darlene: charm RecruitWorker option missing");
            Assert.IsNotNull(cutIn, "recruit_darlene: cut-in RecruitWorker option missing");
            Assert.IsNotNull(intimidate, "recruit_darlene: intimidate option missing");
            Assert.AreEqual(30, charm.requiresRespect);
            Assert.AreEqual(-100, cutIn.cashDelta);

            // Charm rejected at Respect 10.
            DialogueResult charmBlocked = gm.ApplyDialogueOption(charm, "darlene");
            Assert.IsFalse(charmBlocked.success);
            Assert.IsTrue(charmBlocked.error.Contains("Respect 30"), charmBlocked.error);

            // Intimidate: +15 Heat, no recruit.
            DialogueResult scare = gm.ApplyDialogueOption(intimidate);
            Assert.IsTrue(scare.success, scare.error);
            Assert.AreEqual(15, gm.GetCity(Slice.Ashford).heat);
            Assert.AreEqual(0, gm.State.player.underlings.Count);

            // Cut Them In: needs $100 -> give $100 dirty, then recruit.
            gm.AddDirtyCash(100);
            DialogueResult recruited = gm.ApplyDialogueOption(cutIn, "darlene");
            Assert.IsTrue(recruited.success, recruited.error);
            Assert.IsTrue(recruited.actionExecuted);
            Assert.AreEqual(0, gm.State.player.dirtyCash);
            Assert.AreEqual(15, gm.State.player.respect); // 10 + 5
            Assert.AreEqual(1, gm.State.player.underlings.Count);
            Assert.AreEqual("darlene", gm.State.player.underlings[0].underlingId);
            Assert.AreEqual("cut_accept", recruited.nextId);

            // ---- Buy the Spur: start -> pitch -> Cut Them In ($300, BuyBusiness) on ashford_spur
            DialogueTree buy = trees["buy_the_spur"];
            DialogueNode pitch = buy.FindNode("pitch");
            DialogueOption randyCharm = null, randyCutIn = null;
            for (int i = 0; i < pitch.options.Count; i++)
            {
                DialogueAction action;
                pitch.options[i].TryGetAction(out action);
                if (action == DialogueAction.BuyBusiness && pitch.options[i].requiresRespect > 0) randyCharm = pitch.options[i];
                if (action == DialogueAction.BuyBusiness && pitch.options[i].requiresRespect == 0) randyCutIn = pitch.options[i];
            }
            Assert.IsNotNull(randyCharm, "buy_the_spur: charm BuyBusiness option missing");
            Assert.IsNotNull(randyCutIn, "buy_the_spur: cut-in BuyBusiness option missing");
            Assert.AreEqual(40, randyCharm.requiresRespect);
            Assert.AreEqual(0, randyCharm.cashDelta); // charm buys for respect, no cash
            Assert.AreEqual(-300, randyCutIn.cashDelta);

            DialogueResult charmNoRespect = gm.ApplyDialogueOption(randyCharm, Slice.SpurAshford);
            Assert.IsFalse(charmNoRespect.success);
            Assert.IsTrue(charmNoRespect.error.Contains("Respect 40"), charmNoRespect.error);
            Assert.AreEqual(OwnerIds.Neutral, gm.State.FindBusiness(Slice.SpurAshford, out _).owner);

            gm.AddDirtyCash(300); // under the $500 cap (no laundering front yet)
            DialogueResult bought = gm.ApplyDialogueOption(randyCutIn, Slice.SpurAshford);
            Assert.IsTrue(bought.success, bought.error);
            Assert.AreEqual(OwnerIds.Player, gm.State.FindBusiness(Slice.SpurAshford, out _).owner);
            Assert.AreEqual(0, gm.State.player.dirtyCash);
            Assert.AreEqual(50, gm.State.player.cleanCash);
            Assert.AreEqual(20, gm.State.player.respect); // 15 + 5
            Assert.AreEqual(20, gm.State.player.xp);      // takeover XP (+5 recipe? no sale happened)
            Assert.AreEqual(-1, gm.DirtyCashCap());       // owning the Spur lifts the $500 cap
            Assert.IsTrue(gm.State.log.Exists(e => e.type == WorldEventTypes.BusinessBought));
            Assert.AreEqual("cut_accept", bought.nextId);
            Assert.IsNotNull(buy.FindNode(bought.nextId));
        }

        // ------------------------------------------------------------------ shipped JSON: remaining paths & drift guard

        private static WorldCatalog CatalogWithShippedTrees(Dictionary<string, DialogueTree> trees)
        {
            WorldCatalog catalog = Slice.BuildCatalog();
            catalog.dialogueTrees.Clear();
            catalog.dialogueTrees.Add(trees["recruit_darlene"]);
            catalog.dialogueTrees.Add(trees["buy_the_spur"]);
            return catalog;
        }

        private static DialogueOption FindOption(DialogueTree tree, string nodeId, string actionName, bool charm)
        {
            List<DialogueNode> nodes = tree.nodes;
            for (int n = 0; n < nodes.Count; n++)
            {
                DialogueNode node = nodes[n];
                if (nodeId != null && node.id != nodeId) continue;
                for (int o = 0; o < node.options.Count; o++)
                {
                    DialogueOption opt = node.options[o];
                    if (opt.action != actionName) continue;
                    if ((opt.requiresRespect > 0) == charm) return opt;
                }
            }
            Assert.Fail("option not found in " + tree.treeId + ": node=" + (nodeId ?? "*") + " action=" + actionName + " charm=" + charm);
            return null;
        }

        private static DialogueOption FindHeatOption(DialogueTree tree)
        {
            for (int n = 0; n < tree.nodes.Count; n++)
            {
                DialogueNode node = tree.nodes[n];
                for (int o = 0; o < node.options.Count; o++)
                {
                    DialogueOption opt = node.options[o];
                    if (opt.action == DialogueActions.NoneName && opt.heatDelta > 0) return opt;
                }
            }
            Assert.Fail("no Intimidate-style (action None, heatDelta > 0) option in " + tree.treeId);
            return null;
        }

        [Test]
        public void DialogueJson_MatchesBalanceConfigDefaults()
        {
            Dictionary<string, DialogueTree> trees = LoadAuthoredTrees();
            BalanceConfig defaults = new BalanceConfig(); // design-intent defaults (Slice.NewConfig only changes startingCityId)
            DialogueTree recruit = trees["recruit_darlene"];
            DialogueTree buy = trees["buy_the_spur"];

            // 1. Core drift rule: every shipped tree must produce zero warnings against BalanceConfig.
            foreach (KeyValuePair<string, DialogueTree> pair in trees)
            {
                List<string> warnings = DialogueOfferRules.CheckDrift(pair.Value, defaults);
                Assert.AreEqual(0, warnings.Count, pair.Key + " drifts from BalanceConfig defaults:\n" + string.Join("\n", warnings.ToArray()));
            }

            // 2. Number-by-number agreement (plan §05): Darlene 30 / $100; Randy 40 / $300 / $200 (300 - 100); Heat 15.
            DialogueOption darleneCharm = FindOption(recruit, "offer", DialogueActions.RecruitWorkerName, true);
            DialogueOption darleneCutIn = FindOption(recruit, "offer", DialogueActions.RecruitWorkerName, false);
            DialogueOption randyCharm = FindOption(buy, "pitch", DialogueActions.BuyBusinessName, true);
            DialogueOption randyCutIn = FindOption(buy, "pitch", DialogueActions.BuyBusinessName, false);
            DialogueOption randyIntimidatedBuy = FindOption(buy, "intimidated", DialogueActions.BuyBusinessName, false);
            DialogueOption randyIntimidate = FindHeatOption(buy);
            DialogueOption darleneIntimidate = FindHeatOption(recruit);

            Assert.AreEqual(defaults.darleneCharmThreshold, darleneCharm.requiresRespect);        // 30
            Assert.AreEqual(-defaults.darleneCutInCost, darleneCutIn.cashDelta);                 // -100
            Assert.AreEqual(defaults.randyCharmThreshold, randyCharm.requiresRespect);           // 40
            Assert.AreEqual(-defaults.randyCutInCost, randyCutIn.cashDelta);                     // -300
            Assert.AreEqual(-(defaults.randyCutInCost - defaults.randyIntimidateDiscount), randyIntimidatedBuy.cashDelta); // -200
            Assert.AreEqual(defaults.heatOnIntimidate, randyIntimidate.heatDelta);               // 15
            Assert.AreEqual(defaults.heatOnIntimidate, darleneIntimidate.heatDelta);             // 15

            // 3. The guard actually bites: retuning config without the JSON (or vice versa) warns.
            BalanceConfig retunedDiscount = defaults.Clone();
            retunedDiscount.randyIntimidateDiscount = 50; // $250 instead of $200
            Assert.IsTrue(DialogueOfferRules.CheckDrift(buy, retunedDiscount).Count > 0, "discount drift not detected");

            BalanceConfig retunedDarlene = defaults.Clone();
            retunedDarlene.darleneCutInCost = 80;
            Assert.IsTrue(DialogueOfferRules.CheckDrift(recruit, retunedDarlene).Count > 0, "Darlene cut-in drift not detected");

            BalanceConfig retunedHeat = defaults.Clone();
            retunedHeat.heatOnIntimidate = 20;
            Assert.IsTrue(DialogueOfferRules.CheckDrift(buy, retunedHeat).Count > 0, "intimidate heat drift not detected");
            Assert.IsTrue(DialogueOfferRules.CheckDrift(recruit, retunedHeat).Count > 0, "intimidate heat drift not detected (recruit)");

            BalanceConfig retunedRandyCharm = defaults.Clone();
            retunedRandyCharm.randyCharmThreshold = 45;
            Assert.IsTrue(DialogueOfferRules.CheckDrift(buy, retunedRandyCharm).Count > 0, "Randy charm respect drift not detected");

            // Mutating a parsed tree away from config is detected too.
            Dictionary<string, DialogueTree> mutatedTrees = LoadAuthoredTrees(); // fresh parse
            FindOption(mutatedTrees["recruit_darlene"], "offer", DialogueActions.RecruitWorkerName, false).cashDelta = -80;
            Assert.IsTrue(DialogueOfferRules.CheckDrift(mutatedTrees["recruit_darlene"], defaults).Count > 0, "JSON-side drift not detected");
        }

        [Test]
        public void DialogueJson_DarleneCharmPath_RequiresRespect30_ThenRecruits()
        {
            Dictionary<string, DialogueTree> trees = LoadAuthoredTrees();
            WorldCatalog catalog = CatalogWithShippedTrees(trees);
            GameManager gm = Slice.NewGame(null, catalog);
            DialogueTree recruit = catalog.FindDialogueTree("recruit_darlene");

            DialogueResult opener = gm.ApplyDialogueOption(recruit.FindNode("start").options[0]); // -> "offer"
            Assert.IsTrue(opener.success, opener.error);
            Assert.AreEqual("offer", opener.nextId);
            DialogueOption charm = FindOption(recruit, "offer", DialogueActions.RecruitWorkerName, true);
            Assert.AreEqual(30, charm.requiresRespect);

            // At Respect 10 the charm is refused and nothing changes.
            string before = StateSnapshot.Dump(gm.State);
            DialogueResult blocked = gm.ApplyDialogueOption(charm, "darlene");
            Assert.IsFalse(blocked.success);
            Assert.IsTrue(blocked.error.Contains("Respect 30"), blocked.error);
            Assert.AreEqual(before, StateSnapshot.Dump(gm.State));

            // Raise Respect to exactly 30 through GameManager, then charm Darlene: +10 Respect, 0 Heat, no cash.
            gm.AddRespect(20);
            Assert.AreEqual(30, gm.State.player.respect);
            DialogueResult r = gm.ApplyDialogueOption(charm, "darlene");

            Assert.IsTrue(r.success, r.error);
            Assert.AreEqual(DialogueAction.RecruitWorker, r.action);
            Assert.AreEqual("charm_accept", r.nextId);
            Assert.IsNotNull(recruit.FindNode(r.nextId));
            Assert.IsTrue(r.actionExecuted);
            Assert.AreEqual(40, gm.State.player.respect);         // 30 + 10
            Assert.AreEqual(0, gm.GetCity(Slice.Ashford).heat);   // 0 Heat
            Assert.AreEqual(0, gm.State.player.dirtyCash);
            Assert.AreEqual(50, gm.State.player.cleanCash);
            Assert.AreEqual(1, gm.State.player.underlings.Count);
            Assert.AreEqual("darlene", gm.State.player.underlings[0].underlingId);
            Assert.AreEqual(0, gm.State.player.xp);               // recruiting has no XP award

            // The accepted node's follow-up is an End option with an empty nextId.
            DialogueOption end = recruit.FindNode("charm_accept").options[0];
            Assert.AreEqual(DialogueActions.EndName, end.action);
            DialogueResult closed = gm.ApplyDialogueOption(end);
            Assert.IsTrue(closed.success, closed.error);
            Assert.AreEqual("", closed.nextId);
        }

        [Test]
        public void DialogueJson_RandyIntimidate_Then200DirtyBuyBusiness()
        {
            Dictionary<string, DialogueTree> trees = LoadAuthoredTrees();
            WorldCatalog catalog = CatalogWithShippedTrees(trees);
            GameManager gm = Slice.NewGame(null, catalog);
            DialogueTree buy = catalog.FindDialogueTree("buy_the_spur");

            DialogueResult opener = gm.ApplyDialogueOption(buy.FindNode("start").options[1]); // "I heard the Spur might be for sale." -> "pitch"
            Assert.IsTrue(opener.success, opener.error);
            Assert.AreEqual("pitch", opener.nextId);

            gm.AddDirtyCash(200);
            DialogueOption intimidate = FindHeatOption(buy);
            DialogueResult scare = gm.ApplyDialogueOption(intimidate);

            Assert.IsTrue(scare.success, scare.error);
            Assert.AreEqual(DialogueAction.None, scare.action);
            Assert.IsFalse(scare.actionExecuted);
            Assert.AreEqual("intimidated", scare.nextId);
            Assert.AreEqual(15, gm.GetCity(Slice.Ashford).heat); // Heat +15
            Assert.AreEqual(200, gm.State.player.dirtyCash);    // intimidate costs no cash
            Assert.AreEqual(50, gm.State.player.cleanCash);
            Assert.AreEqual(10, gm.State.player.respect);
            Assert.AreEqual(OwnerIds.Neutral, gm.State.FindBusiness(Slice.SpurAshford, out _).owner);

            DialogueNode intimidated = buy.FindNode("intimidated");
            DialogueOption buy200 = FindOption(buy, "intimidated", DialogueActions.BuyBusinessName, false);
            Assert.AreEqual(-200, buy200.cashDelta);             // $300 ask - $100 intimidation discount
            DialogueResult bought = gm.ApplyDialogueOption(buy200, Slice.SpurAshford);

            Assert.IsTrue(bought.success, bought.error);
            Assert.AreEqual(DialogueAction.BuyBusiness, bought.action);
            Assert.AreEqual("intimidated_accept", bought.nextId);
            Assert.IsNotNull(intimidated);
            Assert.IsNotNull(buy.FindNode(bought.nextId));
            Assert.AreEqual(OwnerIds.Player, gm.State.FindBusiness(Slice.SpurAshford, out _).owner);
            Assert.AreEqual(0, gm.State.player.dirtyCash);       // $200 dirty paid in full
            Assert.AreEqual(50, gm.State.player.cleanCash);      // clean cash untouched
            Assert.AreEqual(15, gm.GetCity(Slice.Ashford).heat); // no further heat from the buy option
            Assert.AreEqual(10, gm.State.player.respect);        // no respect delta on the intimidated buy
            Assert.AreEqual(20, gm.State.player.xp);             // business takeover XP
            Assert.AreEqual(-1, gm.DirtyCashCap());              // owning the Spur lifts the dirty cap
        }

        [Test]
        public void DialogueJson_InsufficientDirtyCash_FailsAtomically_EvenWithCleanCash()
        {
            Dictionary<string, DialogueTree> trees = LoadAuthoredTrees();
            WorldCatalog catalog = CatalogWithShippedTrees(trees);

            // Randy's Cut Them In (-$300) with $250 dirty + $250 clean: must fail; clean never counts.
            GameManager gm = Slice.NewGame(null, catalog);
            gm.AddDirtyCash(250);
            gm.AddCleanCash(200); // clean 50 + 200 = 250
            DialogueTree buy = catalog.FindDialogueTree("buy_the_spur");
            DialogueOption cutIn = FindOption(buy, "pitch", DialogueActions.BuyBusinessName, false);
            string before = StateSnapshot.Dump(gm.State);
            DialogueResult denied = gm.ApplyDialogueOption(cutIn, Slice.SpurAshford);
            Assert.IsFalse(denied.success);
            Assert.IsTrue(denied.error.Contains("insufficient dirty cash"), denied.error);
            Assert.AreEqual(before, StateSnapshot.Dump(gm.State));
            Assert.AreEqual(250, gm.State.player.dirtyCash);
            Assert.AreEqual(250, gm.State.player.cleanCash);
            Assert.AreEqual(OwnerIds.Neutral, gm.State.FindBusiness(Slice.SpurAshford, out _).owner);
            Assert.AreEqual(0, gm.State.player.xp);

            // Darlene's Cut Them In (-$100) with $40 dirty + $250 clean: same rule.
            DialogueTree recruit = catalog.FindDialogueTree("recruit_darlene");
            DialogueOption darleneCutIn = FindOption(recruit, "offer", DialogueActions.RecruitWorkerName, false);
            gm.AddDirtyCash(-210); // dirty 40
            gm.AddRespect(10);     // respect 20, so a Respect gate cannot be the reason
            string beforeRecruit = StateSnapshot.Dump(gm.State);
            DialogueResult deniedRecruit = gm.ApplyDialogueOption(darleneCutIn, "darlene");
            Assert.IsFalse(deniedRecruit.success);
            Assert.IsTrue(deniedRecruit.error.Contains("insufficient dirty cash"), deniedRecruit.error);
            Assert.AreEqual(beforeRecruit, StateSnapshot.Dump(gm.State));
            Assert.AreEqual(40, gm.State.player.dirtyCash);
            Assert.AreEqual(250, gm.State.player.cleanCash);
            Assert.AreEqual(0, gm.State.player.underlings.Count);

            // Adding dirty cash to reach the price makes both succeed (dirty only, clean untouched).
            gm.AddDirtyCash(60); // dirty 100
            DialogueResult ok = gm.ApplyDialogueOption(darleneCutIn, "darlene");
            Assert.IsTrue(ok.success, ok.error);
            Assert.AreEqual(0, gm.State.player.dirtyCash);
            Assert.AreEqual(250, gm.State.player.cleanCash);
            Assert.AreEqual(1, gm.State.player.underlings.Count);
        }
    }
}
