using System.Collections.Generic;
using NUnit.Framework;
using Underlord.Core;
using Underlord.Core.Minigames;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// Leap 3 (L8 Syndicate + L9 The Case File + L10 Heartland Corridor, Core wave): full mutation
    /// chemistry (40 ingredients / 25 effects / 25 rules), nemeses (roster, traits, strikes,
    /// sit-down), shell-company laundering, 4-tier law ladder, RICO case file, 4 endings,
    /// storylet director / side stories, 28 districts, New York finale quests, Mod API.
    /// </summary>
    [TestFixture]
    public class Level8To10Tests
    {
        private BalanceConfig _cfg;
        private WorldCatalog _catalog;

        [SetUp]
        public void SetUp()
        {
            GameEvents.Reset();
            _cfg = QuietConfig();
            _catalog = FullCatalog();
        }

        [TearDown]
        public void TearDown()
        {
            GameEvents.Reset();
        }

        // ------------------------------------------------------------------ fixture (L5-L7 fixture + L8-L10 content)

        private static BalanceConfig QuietConfig()
        {
            BalanceConfig cfg = Slice.NewConfig();
            cfg.rivalExpansionBaseChancePerMille = 0;
            return cfg;
        }

        private static void AddEffect(WorldCatalog c, string id, string name, float dur, float glow, float hop)
        {
            c.effects.Add(new EffectData { id = id, displayName = name, durationSec = dur, headScale = 1f, glowEmission = glow, hopHeight = hop });
        }

        private static void AddIngredient(WorldCatalog c, string id, string name, int cost, int valueAdd, int potency, string effectId)
        {
            c.ingredients.Add(new IngredientData { id = id, displayName = name, cost = cost, valueAdd = valueAdd, potency = potency, effectId = effectId, liquidColor = new ColorRGBA(0.5f, 0.5f, 0.5f, 1f) });
        }

        private static void AddNemesis(WorldCatalog c, string id, string archetype, string name, string trait, string home)
        {
            c.nemeses.Add(new NemesisData { id = id, archetypeId = archetype, displayName = name, traitId = trait, homeCityId = home, description = name + " of " + home });
        }

        private static List<DistrictData> Dist(params string[] ids)
        {
            List<DistrictData> list = new List<DistrictData>();
            for (int i = 0; i < ids.Length; i++) list.Add(new DistrictData { id = ids[i], displayName = ids[i], kind = "district" });
            return list;
        }

        private static void Place(WorldCatalog c, string siteId, string districtId)
        {
            BusinessSiteData s = c.FindSite(siteId);
            Assert.IsNotNull(s, "fixture: no site " + siteId);
            s.districtId = districtId;
        }

        /// <summary>The L5-L7 fixture plus the L8-L10 content (mirrors the seeder).</summary>
        private static WorldCatalog FullCatalog()
        {
            WorldCatalog c = Level5To7Tests.FullCatalog();
            // Mirror the seeded catalog's top neon_glow potency (70) so the neon_glow trigger rules fire.
            c.FindIngredient("energy_drink").potency = 70;

            // L8 mutation chemistry: 18 effects, 28 ingredients, 22 rules (3 existing -> 25).
            AddEffect(c, "sparkling", "Sparkling", 16f, 1.6f, 0.3f);
            AddEffect(c, "foggy", "Foggy", 24f, 0.4f, 0f);
            AddEffect(c, "giggly", "Giggly", 18f, 0.2f, 0.45f);
            AddEffect(c, "heavy_lidded", "Heavy-Lidded", 26f, 0f, 0f);
            AddEffect(c, "sugared", "Sugared", 14f, 0.6f, 0.2f);
            AddEffect(c, "focused", "Focused", 20f, 0.3f, 0f);
            AddEffect(c, "paranoid", "Paranoid", 22f, 1.2f, 0.35f);
            AddEffect(c, "euphoric", "Euphoric", 24f, 2.4f, 0.25f);
            AddEffect(c, "mellow", "Mellow", 25f, 0.1f, 0f);
            AddEffect(c, "fuzzy", "Fuzzy", 18f, 0.5f, 0.15f);
            AddEffect(c, "crisp", "Crisp", 12f, 0.9f, 0f);
            AddEffect(c, "lucid", "Lucid", 20f, 1.4f, 0f);
            AddEffect(c, "fiery", "Fiery", 16f, 2.0f, 0.1f);
            AddEffect(c, "frosty", "Frosty", 15f, 1.0f, 0.05f);
            AddEffect(c, "velvety", "Velvety", 23f, 0.7f, 0f);
            AddEffect(c, "chaotic", "Chaotic", 14f, 2.6f, 0.5f);
            AddEffect(c, "serene", "Serene", 27f, 0.3f, 0f);
            AddEffect(c, "static", "Static", 10f, 1.8f, 0.4f);

            AddIngredient(c, "mint_shiver", "Mint Shiver", 4, 3, 50, "frosty");
            AddIngredient(c, "ember_root", "Ember Root", 5, 4, 50, "fiery");
            AddIngredient(c, "hush_moss", "Hush Moss", 5, 3, 40, "mellow");
            AddIngredient(c, "fizz_powder", "Fizz Powder", 4, 4, 50, "sparkling");
            AddIngredient(c, "cloud_berry", "Cloud Berry", 6, 4, 45, "foggy");
            AddIngredient(c, "tickle_peel", "Tickle Peel", 3, 3, 50, "giggly");
            AddIngredient(c, "drowse_nectar", "Drowse Nectar", 7, 5, 55, "heavy_lidded");
            AddIngredient(c, "candy_rind", "Candy Rind", 3, 2, 35, "sugared");
            AddIngredient(c, "clear_root", "Clear Root", 8, 5, 60, "focused");
            AddIngredient(c, "jitter_bean", "Jitter Bean", 4, 4, 65, "paranoid");
            AddIngredient(c, "glow_cap", "Glow Cap", 9, 6, 68, "euphoric");
            AddIngredient(c, "silk_petal", "Silk Petal", 7, 5, 44, "velvety");
            AddIngredient(c, "static_herb", "Static Herb", 5, 4, 45, "static");
            AddIngredient(c, "storm_salt", "Storm Salt", 4, 4, 50, "chaotic");
            AddIngredient(c, "calm_leaf", "Calm Leaf", 6, 3, 40, "serene");
            AddIngredient(c, "bright_bark", "Bright Bark", 4, 3, 35, "crisp");
            AddIngredient(c, "sane_sage", "Sane Sage", 9, 6, 60, "lucid");
            AddIngredient(c, "fuzz_fig", "Fuzz Fig", 4, 3, 30, "fuzzy");
            AddIngredient(c, "amber_drop", "Amber Drop", 6, 4, 62, "neon_glow");
            AddIngredient(c, "velvet_dust", "Velvet Dust", 7, 4, 42, "velvety");
            AddIngredient(c, "ember_flake", "Ember Flake", 4, 3, 40, "fiery");
            AddIngredient(c, "frost_shard", "Frost Shard", 4, 3, 42, "frosty");
            AddIngredient(c, "honey_glaze", "Honey Glaze", 5, 4, 46, "sugared");
            AddIngredient(c, "pip_seed", "Pip Seed", 3, 3, 40, "crisp");
            AddIngredient(c, "murk_root", "Murk Root", 5, 3, 38, "foggy");
            AddIngredient(c, "spark_seed", "Spark Seed", 4, 3, 42, "sparkling");
            AddIngredient(c, "chant_seed", "Chant Seed", 5, 2, 36, "serene");
            AddIngredient(c, "hush_powder", "Hush Powder", 6, 3, 44, "mellow");

            c.mutationRules.Add(new MutationRuleData { baseEffectId = "big_head", ingredientId = "mint_shiver", resultingEffectId = "frosty", crazeWeight = 0.20f });
            c.mutationRules.Add(new MutationRuleData { baseEffectId = "big_head", ingredientId = "ember_root", resultingEffectId = "fiery", crazeWeight = 0.20f });
            c.mutationRules.Add(new MutationRuleData { baseEffectId = "big_head", ingredientId = "hush_moss", resultingEffectId = "mellow", crazeWeight = 0.15f });
            c.mutationRules.Add(new MutationRuleData { baseEffectId = "neon_glow", ingredientId = "fizz_powder", resultingEffectId = "sparkling", crazeWeight = 0.25f });
            c.mutationRules.Add(new MutationRuleData { baseEffectId = "neon_glow", ingredientId = "cloud_berry", resultingEffectId = "foggy", crazeWeight = 0.20f });
            c.mutationRules.Add(new MutationRuleData { baseEffectId = "neon_glow", ingredientId = "jitter_bean", resultingEffectId = "paranoid", crazeWeight = 0.30f });
            c.mutationRules.Add(new MutationRuleData { baseEffectId = "hoppy", ingredientId = "tickle_peel", resultingEffectId = "giggly", crazeWeight = 0.20f });
            c.mutationRules.Add(new MutationRuleData { baseEffectId = "hoppy", ingredientId = "calm_leaf", resultingEffectId = "serene", crazeWeight = 0.20f });
            c.mutationRules.Add(new MutationRuleData { baseEffectId = "flaming", ingredientId = "candy_rind", resultingEffectId = "sugared", crazeWeight = 0.15f });
            c.mutationRules.Add(new MutationRuleData { baseEffectId = "flaming", ingredientId = "storm_salt", resultingEffectId = "chaotic", crazeWeight = 0.30f });
            c.mutationRules.Add(new MutationRuleData { baseEffectId = "munchies", ingredientId = "drowse_nectar", resultingEffectId = "heavy_lidded", crazeWeight = 0.20f });
            c.mutationRules.Add(new MutationRuleData { baseEffectId = "munchies", ingredientId = "glow_cap", resultingEffectId = "euphoric", crazeWeight = 0.25f });
            c.mutationRules.Add(new MutationRuleData { baseEffectId = "munchies", ingredientId = "fuzz_fig", resultingEffectId = "fuzzy", crazeWeight = 0.15f });
            c.mutationRules.Add(new MutationRuleData { baseEffectId = "dreamy", ingredientId = "silk_petal", resultingEffectId = "velvety", crazeWeight = 0.20f });
            c.mutationRules.Add(new MutationRuleData { baseEffectId = "dreamy", ingredientId = "murk_root", resultingEffectId = "foggy", crazeWeight = 0.20f });
            c.mutationRules.Add(new MutationRuleData { baseEffectId = "dreamy", ingredientId = "velvet_dust", resultingEffectId = "velvety", crazeWeight = 0.25f });
            c.mutationRules.Add(new MutationRuleData { baseEffectId = "wired", ingredientId = "static_herb", resultingEffectId = "static", crazeWeight = 0.25f });
            c.mutationRules.Add(new MutationRuleData { baseEffectId = "wired", ingredientId = "bright_bark", resultingEffectId = "crisp", crazeWeight = 0.20f });
            c.mutationRules.Add(new MutationRuleData { baseEffectId = "wired", ingredientId = "chant_seed", resultingEffectId = "serene", crazeWeight = 0.15f });
            c.mutationRules.Add(new MutationRuleData { baseEffectId = "big_head", ingredientId = "spark_seed", resultingEffectId = "sparkling", crazeWeight = 0.15f });
            c.mutationRules.Add(new MutationRuleData { baseEffectId = "hoppy", ingredientId = "honey_glaze", resultingEffectId = "sugared", crazeWeight = 0.15f });
            c.mutationRules.Add(new MutationRuleData { baseEffectId = "neon_glow", ingredientId = "amber_drop", resultingEffectId = "euphoric", crazeWeight = 0.20f });

            // L9 storylets side_01..side_12 (same definitions as the seeder).
            c.storylets.Add(new StoryletData { id = "side_01", preconditions = new List<string> { "day>=3", "sites>=1" }, cooldownTicks = 48, priority = 10, worldEffects = new List<string> { "dirty:+80", "alt:respect:+2" } });
            c.storylets.Add(new StoryletData { id = "side_02", preconditions = new List<string> { "day>=5", "sites>=2", "crisis_resolved>=1" }, cooldownTicks = 48, priority = 12, worldEffects = new List<string> { "clean:+150", "alt:dirty:+60" } });
            c.storylets.Add(new StoryletData { id = "side_03", preconditions = new List<string> { "controls>=1" }, cooldownTicks = -1, priority = 20, worldEffects = new List<string> { "dirty:+120", "heat:+5", "alt:respect:+3" } });
            c.storylets.Add(new StoryletData { id = "side_04", preconditions = new List<string> { "day>=7", "dirty>=500" }, cooldownTicks = 72, priority = 15, worldEffects = new List<string> { "clean:+200", "audit:+5", "alt:heat:+10" } });
            c.storylets.Add(new StoryletData { id = "side_05", preconditions = new List<string> { "evidence>=4" }, cooldownTicks = 48, priority = 18, worldEffects = new List<string> { "dirty:+200", "evidence:ev_09", "alt:respect:+2" } });
            c.storylets.Add(new StoryletData { id = "side_06", preconditions = new List<string> { "shells>=1" }, cooldownTicks = 48, priority = 16, worldEffects = new List<string> { "dirty:+150", "alt:audit:-5" } });
            c.storylets.Add(new StoryletData { id = "side_07", preconditions = new List<string> { "lieutenant:connector" }, cooldownTicks = 72, priority = 14, worldEffects = new List<string> { "dirty:+100", "morale:+5", "alt:respect:+2" } });
            c.storylets.Add(new StoryletData { id = "side_08", preconditions = new List<string> { "trait:green_thumb" }, cooldownTicks = -1, priority = 12, worldEffects = new List<string> { "units:herb:+3", "alt:dirty:+50" } });
            c.storylets.Add(new StoryletData { id = "side_09", preconditions = new List<string> { "nemesis_defeated>=1" }, cooldownTicks = -1, priority = 22, worldEffects = new List<string> { "respect:+5", "dirty:+150", "alt:clean:+100" } });
            c.storylets.Add(new StoryletData { id = "side_10", preconditions = new List<string> { "day>=10", "heat_any>=40" }, cooldownTicks = 36, priority = 17, worldEffects = new List<string> { "clean:+120", "heat:-10", "alt:dirty:+80" } });
            c.storylets.Add(new StoryletData { id = "side_11", preconditions = new List<string> { "evidence>=12", "shells>=1" }, cooldownTicks = 48, priority = 19, worldEffects = new List<string> { "clean:+250", "alt:respect:+4" } });
            c.storylets.Add(new StoryletData { id = "side_12", preconditions = new List<string> { "finale" }, cooldownTicks = -1, priority = 25, worldEffects = new List<string> { "dirty:+200", "respect:+5", "alt:clean:+100" } });

            // L8 nemeses nem_01..nem_06.
            AddNemesis(c, "nem_01", NemesisArchetypes.Kingpin, "Don Marchetti", NemesisTraits.Skimmer, "ashford");
            AddNemesis(c, "nem_02", NemesisArchetypes.Fixer, "Sylvia Vane", NemesisTraits.GrudgeKeeper, "city_b");
            AddNemesis(c, "nem_03", NemesisArchetypes.Butcher, "Big Earl", NemesisTraits.Snitch, "millport");
            AddNemesis(c, "nem_04", NemesisArchetypes.Ghost, "The Ghost", NemesisTraits.CoupPlotter, "st_jude");
            AddNemesis(c, "nem_05", NemesisArchetypes.Warden, "Warden Kroll", NemesisTraits.Kingmaker, "timberline");
            AddNemesis(c, "nem_06", NemesisArchetypes.Heiress, "Heiress Calloway", NemesisTraits.ColdBlooded, "new_york");

            // L10 districts: 28 across the 8 cities, every site placed; one more New York site.
            c.sites.Add(EmpireAndLawTests.Site("new_york_protection", "new_york", "protection", 4));
            c.FindCity("new_york").businessSites.Add("new_york_protection");
            c.FindCity(Slice.Ashford).districts.Add(new DistrictData { id = "cannery_row", displayName = "Cannery Row", kind = "industrial" });
            c.FindCity(Slice.CityB).districts.Add(new DistrictData { id = "airstrip", displayName = "The Airstrip", kind = "industrial" });
            c.FindCity("millport").districts.Add(new DistrictData { id = "rail_yard", displayName = "Rail Yard", kind = "industrial" });
            c.FindCity("st_jude").districts.Add(new DistrictData { id = "orchards", displayName = "Orchards", kind = "rural" });
            c.FindCity("timberline").districts.Add(new DistrictData { id = "ridge", displayName = "The Ridge", kind = "wild" });
            c.FindCity("cedar_crest").districts = Dist("campus", "town_square", "hills");
            c.FindCity("caldera").districts = Dist("capitol", "crater", "foundry");
            c.FindCity("new_york").districts = Dist("midtown", "penthouse_row", "harbor_yard", "subway_row");
            Place(c, "cedar_crest_hq", "hills");
            Place(c, "cedar_crest_club", "town_square");
            Place(c, "cedar_crest_card_room", "campus");
            Place(c, "caldera_hq", "capitol");
            Place(c, "caldera_protection", "foundry");
            Place(c, "caldera_card_room", "crater");
            Place(c, "new_york_hq", "midtown");
            Place(c, "new_york_club", "penthouse_row");
            Place(c, "new_york_pack_shop", "harbor_yard");
            Place(c, "new_york_protection", "subway_row");
            return c;
        }

        private GameManager NewGame(BalanceConfig cfg = null, WorldCatalog catalog = null)
        {
            GameManager gm = new GameManager(cfg ?? _cfg, catalog ?? _catalog);
            gm.NewGame();
            return gm;
        }

        private static void AdvanceToRollover(GameManager gm)
        {
            int to = (int)(24L - (gm.State.tickIndex % 24L));
            if (to <= 0) to = 24;
            gm.AdvanceTicks(to);
        }

        private static bool HasLog(WorldState state, string type)
        {
            for (int i = 0; i < state.log.Count; i++)
            {
                if (state.log[i] != null && state.log[i].type == type) return true;
            }
            return false;
        }

        private static bool HasLog(WorldState state, string type, string summaryPart)
        {
            for (int i = 0; i < state.log.Count; i++)
            {
                WorldEvent e = state.log[i];
                if (e != null && e.type == type && e.summary != null && e.summary.Contains(summaryPart)) return true;
            }
            return false;
        }

        private static void FileAllEvidence(GameManager gm)
        {
            for (int i = 1; i <= 10; i++)
            {
                CaseFileRules.AddEvidence(gm.State, gm.Config, CaseFileRules.EvidenceIdFor(i), gm.State.tickIndex);
            }
        }

        private static void SetFriendly(CityState city, string pillarId)
        {
            PillarState p = CivicRules.FindPillar(city, pillarId);
            Assert.IsNotNull(p, "pillar " + pillarId);
            p.favor = 50;
            p.state = CivicRules.StateFriendly;
        }

        private static NemesisState Nem(GameManager gm, string id)
        {
            NemesisState n = gm.FindNemesis(id);
            Assert.IsNotNull(n, "nemesis " + id);
            return n;
        }

        private string TopIngredientFor(string effectId)
        {
            IngredientData best = null;
            for (int i = 0; i < _catalog.ingredients.Count; i++)
            {
                IngredientData ing = _catalog.ingredients[i];
                if (ing.effectId != effectId) continue;
                if (best == null || ing.potency > best.potency) best = ing;
            }
            return best != null ? best.id : "";
        }

        // ------------------------------------------------------------------ 1. Full mutation chemistry

        [Test]
        public void MutationChemistry_25Effects40Ingredients25Rules_AllRulesResolve()
        {
            Assert.AreEqual(25, _catalog.effects.Count);
            Assert.AreEqual(40, _catalog.ingredients.Count);
            Assert.AreEqual(25, _catalog.mutationRules.Count, "3 L6 rules + 22 L8 rules");
            for (int i = 0; i < _catalog.mutationRules.Count; i++)
            {
                MutationRuleData rule = _catalog.mutationRules[i];
                Assert.IsNotNull(_catalog.FindEffect(rule.baseEffectId), "rule " + i + " base effect exists");
                Assert.IsNotNull(_catalog.FindEffect(rule.resultingEffectId), "rule " + i + " result effect exists");
                Assert.IsNotNull(_catalog.FindIngredient(rule.ingredientId), "rule " + i + " trigger ingredient exists");
                Assert.IsTrue(rule.crazeWeight > 0f, "rule " + i + " has a crazeWeight");
                // Find a base-effect ingredient that dominates the mix (some base ingredients are also
                // triggers for other rules of the same base effect, e.g. amber_drop -> euphoric).
                bool resolved = false;
                for (int pass = 0; pass < _catalog.ingredients.Count && !resolved; pass++)
                {
                    IngredientData cand = _catalog.ingredients[pass];
                    if (cand.effectId != rule.baseEffectId) continue;
                    MixResult mix = MixCalculator.EvaluateAtTick(new MixedBatch(Slice.ProductBourbon, new[] { cand.id, rule.ingredientId }, 1.0f), _cfg, _catalog, 12);
                    if (!mix.valid) continue;
                    if (mix.dominantEffectId != rule.baseEffectId) continue;
                    if (mix.mutationEffectId != rule.resultingEffectId) continue; // another rule keyed on this base fired first for this candidate
                    Assert.AreEqual(rule.resultingEffectId, mix.resolvedEffectId);
                    Assert.AreEqual(rule.crazeWeight, mix.crazeWeight, 1e-6f);
                    Assert.IsTrue(mix.valid, rule.baseEffectId + "+" + rule.ingredientId);
                    resolved = true;
                }
                Assert.IsTrue(resolved, "no ingredient mix resolves rule " + rule.baseEffectId + " + " + rule.ingredientId + " -> " + rule.resultingEffectId);
            }
        }

        [Test]
        public void MutationChemistry_EveryEffectIsReachable_AndNewEffectsCarryIngredients()
        {
            string[] newEffects =
            {
                "sparkling", "foggy", "giggly", "heavy_lidded", "sugared", "focused", "paranoid", "euphoric", "mellow",
                "fuzzy", "crisp", "lucid", "fiery", "frosty", "velvety", "chaotic", "serene", "static"
            };
            for (int i = 0; i < newEffects.Length; i++)
            {
                bool carried = false;
                for (int g = 0; g < _catalog.ingredients.Count; g++) if (_catalog.ingredients[g].effectId == newEffects[i]) carried = true;
                Assert.IsTrue(carried, newEffects[i] + " is carried by an ingredient");
            }
            for (int i = 0; i < _catalog.effects.Count; i++)
            {
                string id = _catalog.effects[i].id;
                bool reachable = false;
                for (int g = 0; g < _catalog.ingredients.Count && !reachable; g++) if (_catalog.ingredients[g].effectId == id) reachable = true;
                for (int r = 0; r < _catalog.mutationRules.Count && !reachable; r++) if (_catalog.mutationRules[r].resultingEffectId == id) reachable = true;
                Assert.IsTrue(reachable, "effect " + id + " must be reachable");
            }
            // A single new ingredient yields its effect directly; the base + trigger mix mutates.
            MixResult directMix = MixCalculator.EvaluateAtTick(new MixedBatch(Slice.ProductBourbon, new[] { "mint_shiver" }, 1.0f), _cfg, _catalog, 12);
            Assert.IsTrue(directMix.valid, directMix.error);
            Assert.AreEqual("frosty", directMix.dominantEffectId);
            Assert.AreEqual("frosty", directMix.resolvedEffectId);
            Assert.AreEqual("", directMix.mutationEffectId);
            MixResult mutated = MixCalculator.EvaluateAtTick(new MixedBatch(Slice.ProductBourbon, new[] { "hot_sauce", "mint_shiver" }, 1.0f), _cfg, _catalog, 12);
            Assert.AreEqual("big_head", mutated.dominantEffectId);
            Assert.AreEqual("frosty", mutated.mutationEffectId, "big_head + mint_shiver -> frosty");
            Assert.AreEqual(0.20f, mutated.crazeWeight, 1e-6f);
            // The L6 three rules still resolve.
            Assert.AreEqual("wired", _catalog.FindMutationRule("flaming", "ghost_pepper").resultingEffectId);
            Assert.AreEqual("dreamy", _catalog.FindMutationRule("munchies", "mushroom_cap").resultingEffectId);
            Assert.AreEqual("dreamy", _catalog.FindMutationRule("hoppy", "blue_lotus").resultingEffectId);
        }

        // ------------------------------------------------------------------ 2. Nemeses

        [Test]
        public void Nemesis_Roster_SeededFromCatalog_SixInContractOrder()
        {
            GameManager gm = NewGame();
            Assert.AreEqual(6, gm.Nemeses.Count);
            string[] archetypes = { NemesisArchetypes.Kingpin, NemesisArchetypes.Fixer, NemesisArchetypes.Butcher, NemesisArchetypes.Ghost, NemesisArchetypes.Warden, NemesisArchetypes.Heiress };
            string[] traits = { NemesisTraits.Skimmer, NemesisTraits.GrudgeKeeper, NemesisTraits.Snitch, NemesisTraits.CoupPlotter, NemesisTraits.Kingmaker, NemesisTraits.ColdBlooded };
            string[] homes = { Slice.Ashford, Slice.CityB, "millport", "st_jude", "timberline", "new_york" };
            for (int i = 0; i < 6; i++)
            {
                NemesisState n = gm.Nemeses[i];
                Assert.AreEqual("nem_0" + (i + 1), n.id);
                Assert.AreEqual(archetypes[i], n.archetypeId, "archetype order");
                Assert.AreEqual(traits[i], n.traitId, "trait order");
                Assert.AreEqual(homes[i], n.cityId, "seat");
                Assert.IsTrue(!string.IsNullOrEmpty(n.displayName));
                Assert.AreEqual(_cfg.nemesisStartGrudge, n.grudge);
                Assert.AreEqual(_cfg.nemesisStartStanding, n.standing);
                Assert.IsTrue(n.active);
                Assert.IsFalse(n.defeated);
                Assert.AreEqual(0, n.coupProgress);
            }
            Assert.AreEqual("skimmer", NemesisTraits.Skimmer);
            Assert.AreEqual("grudge_keeper", NemesisTraits.GrudgeKeeper);
            Assert.AreEqual("snitch", NemesisTraits.Snitch);
            Assert.AreEqual("coup_plotter", NemesisTraits.CoupPlotter);
            Assert.AreEqual("kingmaker", NemesisTraits.Kingmaker);
            Assert.AreEqual("cold_blooded", NemesisTraits.ColdBlooded);
        }

        [Test]
        public void Nemesis_Roster_EmptyWithoutCatalogNemeses()
        {
            WorldCatalog noNemeses = Level5To7Tests.FullCatalog();
            Assert.AreEqual(0, NemesisRules.GenerateRoster(_cfg, noNemeses).Count);
            GameManager gm = NewGame(_cfg, noNemeses);
            Assert.AreEqual(0, gm.Nemeses.Count, "a catalog without NemesisData seeds none (older fixtures stay untouched)");
            Assert.AreEqual(0, NemesisRules.ProcessDailyRollover(gm.State, _cfg, noNemeses, 24));
            Assert.IsFalse(gm.TryStrikeNemesis("nem_01").success);
        }

        [Test]
        public void Nemesis_Skimmer_StealsStockpile_AndTrucePauses()
        {
            GameManager gm = NewGame();
            Assert.IsTrue(gm.TryBuyBusiness("ashford_spur", 0).success);
            BusinessState spur = gm.State.FindBusiness("ashford_spur", out _);
            spur.stockpile = 100;
            NemesisState skimmer = Nem(gm, "nem_01");
            Assert.AreEqual(NemesisTraits.Skimmer, skimmer.traitId);

            int actions = NemesisRules.ProcessDailyRollover(gm.State, _cfg, _catalog, 24);
            Assert.IsTrue(actions >= 1, "the skimmer acts at the rollover");
            Assert.AreEqual(95, spur.stockpile, "100 - floor(5% of 100)");
            Assert.IsTrue(HasLog(gm.State, WorldEventTypes.NemesisSkim, "skimmed $5"));
            int skims = gm.State.log.FindAll(e => e.type == WorldEventTypes.NemesisSkim).Count;

            spur.stockpile = 100;
            skimmer.truceUntilTick = 100;
            NemesisRules.ProcessDailyRollover(gm.State, _cfg, _catalog, 48);
            Assert.AreEqual(100, spur.stockpile, "a truce pauses the skimmer");
            Assert.AreEqual(skims, gm.State.log.FindAll(e => e.type == WorldEventTypes.NemesisSkim).Count, "no new skim during the truce");
        }

        [Test]
        public void Nemesis_Grudge_GrowsDaily_GrudgeKeeperDoubles()
        {
            GameManager gm = NewGame();
            NemesisState skimmer = Nem(gm, "nem_01");
            NemesisState keeper = Nem(gm, "nem_02");
            int grudgeBefore = skimmer.grudge;
            NemesisRules.ProcessDailyRollover(gm.State, _cfg, _catalog, 24);
            Assert.AreEqual(grudgeBefore + 1, skimmer.grudge, "skimmer grudge +1");
            Assert.AreEqual(grudgeBefore + 1, keeper.grudge - 1, "grudge_keeper gets one more than the base gain");
            int keeperAfter = keeper.grudge;
            Assert.AreEqual(grudgeBefore + 2, keeperAfter);
            skimmer.grudge = 100;
            NemesisRules.ProcessDailyRollover(gm.State, _cfg, _catalog, 48);
            Assert.AreEqual(100, skimmer.grudge, "grudge clamps at 100");
        }

        [Test]
        public void Nemesis_Snitch_AddsHeatAndAudit_AndFilesStatement()
        {
            BalanceConfig cfg = QuietConfig();
            cfg.nemesisSnitchEvidenceChancePerMille = 1000;
            GameManager gm = NewGame(cfg);
            CityState millport = gm.State.FindCity("millport");
            Assert.AreEqual(0, millport.heat);
            Assert.AreEqual(0, millport.auditHeat);
            NemesisRules.ProcessDailyRollover(gm.State, cfg, _catalog, 24);
            Assert.AreEqual(cfg.nemesisSnitchHeatPerDay, millport.heat, "snitch leaks Heat");
            Assert.AreEqual(cfg.nemesisSnitchAuditPerDay, millport.auditHeat, "snitch leaks to the IRS too");
            Assert.IsTrue(HasLog(gm.State, WorldEventTypes.NemesisSnitch));
            Assert.IsTrue(CaseFileRules.HasEvidence(gm.State, "ev_04"), "the informant statement is filed");
            Assert.AreEqual(1, gm.CaseFile.Count);
            NemesisRules.ProcessDailyRollover(gm.State, cfg, _catalog, 48);
            Assert.AreEqual(1, gm.CaseFile.Count, "AddEvidence de-dupes ev_04");
        }

        [Test]
        public void Nemesis_CoupPlotter_Accumulates_AndCoupsAt100()
        {
            GameManager gm = NewGame();
            NemesisState plotter = Nem(gm, "nem_04");
            Assert.AreEqual("st_jude", plotter.cityId);
            NemesisRules.ProcessDailyRollover(gm.State, _cfg, _catalog, 24);
            Assert.AreEqual(_cfg.nemesisCoupProgressPerDay, plotter.coupProgress, "progress +10 on day 2");

            Assert.IsTrue(gm.TryBuyBusiness("st_jude_protection", 0).success);
            Assert.IsTrue(gm.TryBuyBusiness("st_jude_club", 0).success);
            BusinessState protection = gm.State.FindBusiness("st_jude_protection", out _);
            BusinessState club = gm.State.FindBusiness("st_jude_club", out _);
            plotter.coupProgress = 90;
            NemesisRules.ProcessDailyRollover(gm.State, _cfg, _catalog, 48);
            Assert.AreEqual(0, plotter.coupProgress, "coupProgress resets after the coup");
            Assert.AreEqual(100 - _cfg.nemesisCoupIntegrityLoss, protection.integrity, "owned sites lose 20 integrity");
            Assert.AreEqual(100 - _cfg.nemesisCoupIntegrityLoss, club.integrity);
            string flippedOwner = protection.owner == plotter.id ? protection.owner : club.owner;
            Assert.AreEqual(plotter.id, flippedOwner, "one owned non-HQ site flips to the nemesis");
            Assert.AreEqual(1, (protection.owner == plotter.id ? 0 : 1) + (club.owner == plotter.id ? 0 : 1), "exactly one site flips");
            Assert.IsTrue(HasLog(gm.State, WorldEventTypes.NemesisCoup, "launched a coup"));
            Assert.IsTrue(CaseFileRules.HasEvidence(gm.State, "ev_08"), "coup witness statement filed");
        }

        [Test]
        public void Nemesis_Kingmaker_BoostsRivalAggression_Capped()
        {
            GameManager gm = NewGame();
            CityState timberline = gm.State.FindCity("timberline");
            Assert.AreEqual(0, timberline.rivalAggressionBonus);
            NemesisRules.ProcessDailyRollover(gm.State, _cfg, _catalog, 24);
            Assert.AreEqual(_cfg.nemesisKingmakerBonusPerDay, timberline.rivalAggressionBonus, "kingmaker pumps rival aggression");
            timberline.rivalAggressionBonus = _cfg.nemesisKingmakerBonusCap;
            NemesisRules.ProcessDailyRollover(gm.State, _cfg, _catalog, 48);
            Assert.AreEqual(_cfg.nemesisKingmakerBonusCap, timberline.rivalAggressionBonus, "capped");
        }

        [Test]
        public void Nemesis_Strike_CostRollReward_AndColdBlooded()
        {
            BalanceConfig cfg = QuietConfig();
            cfg.nemesisStrikeBaseChancePerMille = 1000;
            GameManager gm = NewGame(cfg);
            Assert.IsFalse(gm.TryStrikeNemesis("nem_99").success, "unknown nemesis");
            Assert.IsFalse(gm.TryStrikeNemesis("nem_01").success, "no dirty cash");
            Assert.IsTrue(gm.TryBuyBusiness("ashford_spur", 0).success); // laundering front lifts the dirty cap
            gm.AddDirtyCash(500);
            NemesisState target = Nem(gm, "nem_01");
            int grudgeBefore = target.grudge;
            CoreResult hit = gm.TryStrikeNemesis("nem_01");
            Assert.IsTrue(hit.success, hit.error);
            Assert.IsTrue(target.defeated, "1000 per mille strike defeats");
            Assert.IsFalse(target.active);
            Assert.AreEqual(0, target.coupProgress);
            Assert.AreEqual(500 - cfg.nemesisStrikeDirtyCost + cfg.nemesisDefeatDirtyReward, gm.State.player.dirtyCash, "cost 150, reward 300");
            Assert.AreEqual(cfg.startRespect + cfg.nemesisDefeatRespectReward, gm.State.player.respect, "reward Respect");
            Assert.AreEqual(grudgeBefore + cfg.nemesisStrikeGrudgeGain, target.grudge);
            Assert.AreEqual(cfg.nemesisStrikeHeatCost, gm.State.FindCity("ashford").heat, "strike Heat in their city");
            Assert.IsTrue(HasLog(gm.State, WorldEventTypes.NemesisDefeated, "defeated in"));
            Assert.IsFalse(gm.TryStrikeNemesis("nem_01").success, "cannot strike a defeated nemesis");

            // cold_blooded: base 600 - 250 = 350 per mille.
            Assert.AreEqual(1000, cfg.nemesisStrikeBaseChancePerMille);
            BalanceConfig defaults = QuietConfig();
            Assert.AreEqual(350, NemesisRules.StrikeChancePerMille(Nem(gm, "nem_06"), defaults), "cold_blooded: 600 - 250");
            Assert.AreEqual(600, NemesisRules.StrikeChancePerMille(Nem(gm, "nem_02"), defaults));
            Assert.AreEqual("cold_blooded", Nem(gm, "nem_06").traitId);
        }

        [Test]
        public void Nemesis_Strike_FailureLogsEvent_TruceBlocksStrike()
        {
            BalanceConfig cfg = QuietConfig();
            cfg.nemesisStrikeBaseChancePerMille = 0;
            GameManager gm = NewGame(cfg);
            Assert.IsTrue(gm.TryBuyBusiness("ashford_spur", 0).success);
            gm.AddDirtyCash(500);
            NemesisState target = Nem(gm, "nem_02");
            target.truceUntilTick = 30;
            CoreResult truce = gm.TryStrikeNemesis("nem_02");
            Assert.IsFalse(truce.success);
            Assert.IsTrue(truce.error.Contains("truce"), truce.error);
            target.truceUntilTick = 0;
            Assert.IsTrue(gm.TryStrikeNemesis("nem_02").success);
            Assert.IsFalse(target.defeated, "0 per mille never defeats");
            Assert.AreEqual(350, gm.State.player.dirtyCash, "cost paid, no reward");
            Assert.IsTrue(HasLog(gm.State, WorldEventTypes.NemesisStrike, "failed"));
        }

        // ------------------------------------------------------------------ 2b. Sit-down negotiation

        [Test]
        public void SitDown_Begin_Validation_And_State()
        {
            GameManager gm = NewGame();
            Assert.IsFalse(gm.SitDown.active);
            Assert.IsFalse(gm.TryBeginSitDown("nem_99").success, "unknown nemesis");
            NemesisState target = Nem(gm, "nem_02");
            target.truceUntilTick = 30;
            Assert.IsFalse(gm.TryBeginSitDown("nem_02").success, "truce blocks a sit-down");
            target.truceUntilTick = 0;
            CoreResult ok = gm.TryBeginSitDown("nem_02");
            Assert.IsTrue(ok.success, ok.error);
            Assert.IsTrue(gm.SitDown.active);
            Assert.AreEqual("nem_02", gm.SitDown.nemesisId);
            Assert.AreEqual(1, gm.SitDown.round);
            Assert.AreEqual(_cfg.sitDownStartLeverage, gm.SitDown.playerLeverage);
            Assert.AreEqual(_cfg.sitDownStartLeverage, gm.SitDown.nemesisLeverage);
            Assert.AreEqual("begun", gm.SitDown.lastOutcome);
            Assert.IsTrue(HasLog(gm.State, WorldEventTypes.SitDownBegun, "Sit-down began"));
            Assert.IsFalse(gm.TryBeginSitDown("nem_02").success, "already active");

            NemesisState dead = Nem(gm, "nem_03");
            dead.defeated = true;
            dead.active = false;
            gm.SitDown.active = false;
            Assert.IsFalse(gm.TryBeginSitDown("nem_03").success, "defeated nemesis");
        }

        [Test]
        public void SitDown_SixMoves_AdjustLeverageDeterministically()
        {
            // demand_tribute: player +15, nemesis +5.
            GameManager gm = NewGame();
            gm.TryBeginSitDown("nem_02");
            Assert.IsTrue(gm.TrySitDownMove(SitDownMoves.DemandTribute).success);
            Assert.AreEqual(65, gm.SitDown.playerLeverage);
            Assert.AreEqual(55, gm.SitDown.nemesisLeverage);
            Assert.AreEqual(2, gm.SitDown.round);
            Assert.AreEqual(SitDownMoves.DemandTribute, gm.SitDown.lastOutcome);

            // reveal_leverage: player +25, nemesis -5.
            gm = NewGame();
            gm.TryBeginSitDown("nem_02");
            Assert.IsTrue(gm.TrySitDownMove(SitDownMoves.RevealLeverage).success);
            Assert.AreEqual(75, gm.SitDown.playerLeverage);
            Assert.AreEqual(45, gm.SitDown.nemesisLeverage);

            // threaten: success 1000 -> +20 / +5; failure 0 -> -10 / +15.
            BalanceConfig sure = QuietConfig();
            sure.sitDownThreatenSuccessPerMille = 1000;
            gm = NewGame(sure);
            gm.TryBeginSitDown("nem_02");
            Assert.IsTrue(gm.TrySitDownMove(SitDownMoves.Threaten).success);
            Assert.AreEqual(70, gm.SitDown.playerLeverage);
            Assert.AreEqual(55, gm.SitDown.nemesisLeverage);
            BalanceConfig never = QuietConfig();
            never.sitDownThreatenSuccessPerMille = 0;
            gm = NewGame(never);
            gm.TryBeginSitDown("nem_02");
            Assert.IsTrue(gm.TrySitDownMove(SitDownMoves.Threaten).success);
            Assert.AreEqual(40, gm.SitDown.playerLeverage);
            Assert.AreEqual(65, gm.SitDown.nemesisLeverage);

            // concede_territory: player -15, nemesis -15, grudge -10, standing +15.
            gm = NewGame();
            gm.TryBeginSitDown("nem_02");
            NemesisState n = Nem(gm, "nem_02");
            Assert.IsTrue(gm.TrySitDownMove(SitDownMoves.ConcedeTerritory).success);
            Assert.AreEqual(35, gm.SitDown.playerLeverage);
            Assert.AreEqual(35, gm.SitDown.nemesisLeverage);
            Assert.AreEqual(0, n.grudge, "grudge 10 - 10");
            Assert.AreEqual(15, n.standing, "standing 0 + 15");
            Assert.AreEqual(SitDownMoves.ConcedeTerritory, gm.SitDown.lastOutcome);

            // offer_truce (not accepted): player +5, nemesis -5.
            BalanceConfig noTruce = QuietConfig();
            noTruce.sitDownTruceAcceptPerMille = 0;
            gm = NewGame(noTruce);
            gm.TryBeginSitDown("nem_02");
            Assert.IsTrue(gm.TrySitDownMove(SitDownMoves.OfferTruce).success);
            Assert.IsTrue(gm.SitDown.active, "no acceptance: round 2");
            Assert.AreEqual(55, gm.SitDown.playerLeverage);
            Assert.AreEqual(45, gm.SitDown.nemesisLeverage);

            // walk_out: ends at once, nothing else changes; further moves fail.
            gm = NewGame();
            gm.TryBeginSitDown("nem_02");
            Assert.IsTrue(gm.TrySitDownMove(SitDownMoves.WalkOut).success);
            Assert.IsFalse(gm.SitDown.active);
            Assert.AreEqual("walk_out", gm.SitDown.lastOutcome);
            Assert.AreEqual(1, gm.SitDown.round);
            Assert.AreEqual(50, gm.SitDown.playerLeverage);
            Assert.IsTrue(HasLog(gm.State, WorldEventTypes.SitDownResult, "walked out"));
            CoreResult after = gm.TrySitDownMove(SitDownMoves.DemandTribute);
            Assert.IsFalse(after.success);
            Assert.IsTrue(after.error.Contains("no sit-down active"), after.error);

            // unknown move fails and leaves the sit-down running.
            gm = NewGame();
            gm.TryBeginSitDown("nem_02");
            Assert.IsFalse(gm.TrySitDownMove("moonwalk").success);
            Assert.IsTrue(gm.SitDown.active);
            Assert.AreEqual(50, gm.SitDown.playerLeverage);
        }

        [Test]
        public void SitDown_Terminal_Tribute_PaysAndTruces()
        {
            BalanceConfig sure = QuietConfig();
            sure.sitDownThreatenSuccessPerMille = 1000;
            GameManager gm = NewGame(sure);
            Assert.IsTrue(gm.TryBeginSitDown("nem_02").success);
            Assert.IsTrue(gm.TrySitDownMove(SitDownMoves.RevealLeverage).success); // 75 / 45
            Assert.IsTrue(gm.SitDown.active);
            Assert.IsTrue(gm.TrySitDownMove(SitDownMoves.DemandTribute).success); // 90 / 50 -> tribute
            Assert.IsFalse(gm.SitDown.active);
            Assert.AreEqual("tribute", gm.SitDown.lastOutcome);
            NemesisState n = Nem(gm, "nem_02");
            Assert.AreEqual(_cfg.sitDownTributeDirty, gm.State.player.dirtyCash, "tribute pays $250 dirty");
            Assert.AreEqual(0, n.grudge, "grudge 10 - 10");
            Assert.AreEqual(-_cfg.sitDownStandingStep, n.standing, "standing 0 - 15");
            Assert.AreEqual(7L + _cfg.sitDownTruceTicks, n.truceUntilTick, "truce until tick + 72");
            Assert.IsTrue(HasLog(gm.State, WorldEventTypes.SitDownResult, "tribute"));
            Assert.IsTrue(gm.TrySitDownMove(SitDownMoves.WalkOut).success == false, "sit-down over");
        }

        [Test]
        public void SitDown_Terminal_Truce_And_Breakdown_AndRoundLimit()
        {
            // offer_truce accepted while not behind -> truce.
            BalanceConfig accept = QuietConfig();
            accept.sitDownTruceAcceptPerMille = 1000;
            GameManager gm = NewGame(accept);
            gm.TryBeginSitDown("nem_02");
            Assert.IsTrue(gm.TrySitDownMove(SitDownMoves.OfferTruce).success);
            Assert.IsFalse(gm.SitDown.active);
            Assert.AreEqual("truce", gm.SitDown.lastOutcome);
            NemesisState n = Nem(gm, "nem_02");
            Assert.AreEqual(7L + _cfg.sitDownTruceTicks, n.truceUntilTick);
            Assert.AreEqual(0, n.grudge, "truce relieves 10 grudge");
            Assert.AreEqual(_cfg.sitDownStandingStep, n.standing);
            Assert.IsTrue(HasLog(gm.State, WorldEventTypes.SitDownResult, "truce until tick 79"));
            Assert.IsFalse(CaseFileRules.HasEvidence(gm.State, "ev_09"), "a truce leaves no witness");

            // threaten backfires twice: nemesis leverage 50 -> 65 -> 80 -> breakdown.
            BalanceConfig fail = QuietConfig();
            fail.sitDownThreatenSuccessPerMille = 0;
            gm = NewGame(fail);
            gm.TryBeginSitDown("nem_02");
            Assert.IsTrue(gm.TrySitDownMove(SitDownMoves.Threaten).success); // 40 / 65
            Assert.IsTrue(gm.SitDown.active);
            Assert.IsTrue(gm.TrySitDownMove(SitDownMoves.Threaten).success); // 30 / 80 -> breakdown
            Assert.IsFalse(gm.SitDown.active);
            Assert.AreEqual("breakdown", gm.SitDown.lastOutcome);
            n = Nem(gm, "nem_02");
            Assert.AreEqual(10 + _cfg.sitDownBreakdownGrudge, n.grudge, "10 + 15");
            Assert.AreEqual(-_cfg.sitDownStandingStep, n.standing);
            Assert.IsTrue(CaseFileRules.HasEvidence(gm.State, "ev_09"), "a breakdown leaves a witness statement");
            Assert.IsTrue(HasLog(gm.State, WorldEventTypes.SitDownResult, "breakdown"));

            // Round limit: 5 concessions (both move down equally) -> equal leverage -> breakdown.
            BalanceConfig noTruce = QuietConfig();
            noTruce.sitDownTruceAcceptPerMille = 0;
            gm = NewGame(noTruce);
            gm.TryBeginSitDown("nem_02");
            for (int i = 0; i < 4; i++) Assert.IsTrue(gm.TrySitDownMove(SitDownMoves.ConcedeTerritory).success);
            Assert.IsTrue(gm.SitDown.active, "round 4 done, round 5 still to play");
            Assert.AreEqual(5, gm.SitDown.round);
            Assert.IsTrue(gm.TrySitDownMove(SitDownMoves.ConcedeTerritory).success);
            Assert.IsFalse(gm.SitDown.active);
            Assert.AreEqual("breakdown", gm.SitDown.lastOutcome, "equal leverage at the round limit is a breakdown");
        }

        // ------------------------------------------------------------------ 3. Shell companies

        [Test]
        public void ShellRules_TierTunables_And_FormValidation()
        {
            string[] tiers = { "corner_store", "holding_co", "trust", "foundation" };
            int[] costs = { 800, 2400, 6000, 15000 };
            int[] caps = { 200, 600, 1200, 4000 };
            int[] risks = { 10, 20, 30, 50 };
            for (int i = 0; i < 4; i++)
            {
                Assert.AreEqual(i, ShellRules.TierIndex(tiers[i]));
                Assert.AreEqual(costs[i], ShellRules.SetupCost(tiers[i], _cfg), tiers[i] + " setup cost");
                Assert.AreEqual(caps[i], ShellRules.DailyCapacity(tiers[i], _cfg), tiers[i] + " capacity");
                Assert.AreEqual(risks[i], ShellRules.AuditRiskPerMille(tiers[i], _cfg), tiers[i] + " audit risk");
            }
            Assert.AreEqual(-1, ShellRules.TierIndex("nope"));
            GameManager gm = NewGame();
            Assert.IsFalse(gm.TryFormShell("nope", "corner_store").success, "unknown city");
            Assert.IsFalse(gm.TryFormShell(Slice.Ashford, "shell_llc").success, "unknown tier");
            Assert.IsFalse(gm.TryFormShell(Slice.Ashford, "corner_store").success, "clean 50 < 800");
            gm.AddCleanCash(750);
            CoreResult ok = gm.TryFormShell(Slice.Ashford, "corner_store");
            Assert.IsTrue(ok.success, ok.error);
            Assert.AreEqual(0, gm.State.player.cleanCash, "50 + 750 - 800");
            Assert.AreEqual(1, gm.Shells.Count);
            Assert.AreEqual("corner_store", gm.Shells[0].tierId);
            Assert.AreEqual(Slice.Ashford, gm.Shells[0].cityId);
            Assert.AreEqual(7L, gm.Shells[0].formedTick);
            Assert.AreEqual(0, gm.Shells[0].audited);
            Assert.IsTrue(HasLog(gm.State, WorldEventTypes.ShellFormed));
            Assert.IsFalse(gm.TryFormShell(Slice.Ashford, "holding_co").success, "clean 0 < 2400");
        }

        [Test]
        public void ShellRules_LaunderDaily_And_AuditSeizure_LedgerEvidence()
        {
            BalanceConfig cfg = QuietConfig();
            cfg.shellAuditRiskPerMille = new List<int> { 1000, 1000, 1000, 1000 };
            GameManager gm = NewGame(cfg);
            Assert.IsTrue(gm.TryBuyBusiness("ashford_spur", 0).success); // lifts the dirty cap
            gm.AddCleanCash(750); // clean 800
            Assert.IsTrue(gm.TryFormShell(Slice.Ashford, "corner_store").success);
            gm.AddDirtyCash(1000);

            int laundered = ShellRules.LaunderDaily(gm.State, cfg, _catalog, 24);
            Assert.AreEqual(200, laundered, "corner_store capacity 200");
            Assert.AreEqual(800, gm.State.player.dirtyCash);
            Assert.AreEqual(200L, gm.State.player.totalLaundered);
            Assert.IsTrue(HasLog(gm.State, WorldEventTypes.ShellLaundered, "laundered $200"));
            Assert.AreEqual(0, ShellRules.LaunderDaily(gm.State, cfg, _catalog, 30), "not a rollover: no laundering");

            int audits = ShellRules.ProcessAudits(gm.State, cfg, _catalog, 24);
            Assert.AreEqual(1, audits, "risk 1000 per mille always audits");
            Assert.AreEqual(720, gm.State.player.dirtyCash, "800 - floor(10%)");
            Assert.AreEqual(1, gm.Shells[0].audited);
            Assert.IsTrue(HasLog(gm.State, WorldEventTypes.ShellAudited, "$80 seized"));
            Assert.IsTrue(CaseFileRules.HasEvidence(gm.State, "ev_05"), "the shell ledger is filed as evidence");

            // 0 risk: no audit.
            BalanceConfig safe = QuietConfig();
            safe.shellAuditRiskPerMille = new List<int> { 0, 0, 0, 0 };
            GameManager clean = NewGame(safe);
            clean.AddCleanCash(750);
            Assert.IsTrue(clean.TryFormShell(Slice.Ashford, "corner_store").success);
            Assert.AreEqual(0, ShellRules.ProcessAudits(clean.State, safe, _catalog, 24));
            Assert.AreEqual(0, clean.Shells[0].audited);
        }

        [Test]
        public void ShellRules_LowerAuditHeatGain_By25Percent()
        {
            GameManager gm = NewGame();
            Assert.IsTrue(gm.TryBuyBusiness("redmesa_card_room", 0).success);
            gm.AddDirtyCash(500);
            CityState cityB = gm.State.FindCity(Slice.CityB);
            Assert.AreEqual(5, TaxRules.DailyGain(gm.State, cityB, _catalog, _cfg), "3 + 500/250");
            gm.AddCleanCash(750);
            Assert.IsTrue(gm.TryFormShell(Slice.CityB, "corner_store").success);
            Assert.IsTrue(ShellRules.HasShellInCity(gm.State, Slice.CityB));
            Assert.AreEqual(3, TaxRules.DailyGain(gm.State, cityB, _catalog, _cfg), "floor(5 * 0.75) = 3");
            Assert.AreEqual(0, TaxRules.DailyGain(gm.State, gm.State.FindCity(Slice.Ashford), _catalog, _cfg), "Ashford has no fronts or shells -> 0");
        }

        // ------------------------------------------------------------------ 4. Law tiers

        [Test]
        public void LawTierRules_Mapping_BeatViceTroopersRico_AndLabels()
        {
            Assert.AreEqual(4, LawTiers.All.Length);
            Assert.AreEqual("beat_cops", LawTiers.BeatCops);
            Assert.AreEqual("vice_narcotics", LawTiers.ViceNarcotics);
            Assert.AreEqual("state_troopers", LawTiers.StateTroopers);
            Assert.AreEqual("rico_task_force", LawTiers.RicoTaskForce);
            Assert.AreEqual(0, LawTierRules.RankOf(LawTiers.BeatCops));
            Assert.AreEqual(3, LawTierRules.RankOf(LawTiers.RicoTaskForce));
            Assert.AreEqual(-1, LawTierRules.RankOf("nope"));
            Assert.AreEqual("Beat cops", LawTierRules.LabelFor(LawTiers.BeatCops));
            Assert.AreEqual("Vice & Narcotics", LawTierRules.LabelFor(LawTiers.ViceNarcotics));
            Assert.AreEqual("State Troopers", LawTierRules.LabelFor(LawTiers.StateTroopers));
            Assert.AreEqual("RICO Task Force", LawTierRules.LabelFor(LawTiers.RicoTaskForce));
            Assert.IsFalse(LawTierRules.IsTrooperOrHigher(LawTiers.ViceNarcotics));
            Assert.IsTrue(LawTierRules.IsTrooperOrHigher(LawTiers.StateTroopers));
            Assert.IsTrue(LawTierRules.IsTrooperOrHigher(LawTiers.RicoTaskForce));

            GameManager gm = NewGame();
            CityState ash = gm.State.FindCity(Slice.Ashford);
            Assert.AreEqual(LawTiers.BeatCops, LawTierRules.TierFor(gm.State, Slice.Ashford, _cfg, _catalog), "heat 0");
            ash.heat = 40;
            Assert.AreEqual(LawTiers.BeatCops, LawTierRules.TierFor(gm.State, Slice.Ashford, _cfg, _catalog), "1 star, low-threat city");
            CityState timberline = gm.State.FindCity("timberline");
            timberline.heat = 40;
            Assert.AreEqual(LawTiers.ViceNarcotics, LawTierRules.TierFor(gm.State, "timberline", _cfg, _catalog), "1 star in a threat-4 city escalates to vice");
            ash.heat = 60;
            Assert.AreEqual(LawTiers.ViceNarcotics, LawTierRules.TierFor(gm.State, Slice.Ashford, _cfg, _catalog), "2 stars");
            ash.heat = 80;
            Assert.AreEqual(LawTiers.StateTroopers, LawTierRules.TierFor(gm.State, Slice.Ashford, _cfg, _catalog), "3 stars");
            Assert.AreEqual(LawTiers.StateTroopers, LawTierRules.TierFor(gm.State, Slice.Ashford, _cfg), "3-arg overload (Heat + case weight)");
            for (int i = 1; i <= 5; i++) CaseFileRules.AddEvidence(gm.State, _cfg, CaseFileRules.EvidenceIdFor(i), 7); // 12 weight
            Assert.AreEqual(LawTiers.RicoTaskForce, LawTierRules.TierFor(gm.State, Slice.Ashford, _cfg, _catalog), "case weight 12 -> RICO");
            Assert.AreEqual(LawTiers.RicoTaskForce, LawTierRules.TierFor(gm.State, "new_york", _cfg, _catalog), "RICO is statewide");
        }

        [Test]
        public void LawTier_BeatCops_ExtraHeatDecay_ViceNoBonus()
        {
            GameManager gm = NewGame();
            CityState ash = gm.State.FindCity(Slice.Ashford);
            ash.heat = 10;
            gm.State.tickIndex = 24;
            LawSim.Tick(gm.State, _cfg, _catalog, 24);
            Assert.AreEqual(6, ash.heat, "10 - 3 - 1 (beat_cops)");
            ash.heat = 60; // 2 stars -> vice, no beat bonus
            LawSim.Tick(gm.State, _cfg, _catalog, 48);
            Assert.AreEqual(57, ash.heat, "60 - 3 (vice tier, no beat bonus)");
        }

        [Test]
        public void LawTier_ViceRaid_AtHighHeat_AndRicoSeizure_WithEvidence()
        {
            GameManager gm = NewGame();
            Assert.IsTrue(gm.TryBuyBusiness("redmesa_card_room", 0).success);
            CityState cityB = gm.State.FindCity(Slice.CityB);
            BusinessState site = gm.State.FindBusiness("redmesa_card_room", out _);
            cityB.heat = 60; // 2 stars -> vice_narcotics
            int events = LawTierRules.ProcessRollover(gm.State, _cfg, _catalog, 24);
            Assert.AreEqual(1, events);
            Assert.AreEqual(100 - _cfg.lawTierViceRaidIntegrityLoss, site.integrity, "vice raid knocks 5 integrity");
            Assert.IsTrue(HasLog(gm.State, WorldEventTypes.LawRaid, "Vice & Narcotics raid"));
            cityB.heat = 0; // beat_cops: no raid
            site.integrity = 100;
            Assert.AreEqual(0, LawTierRules.ProcessRollover(gm.State, _cfg, _catalog, 48));
            Assert.AreEqual(100, site.integrity);

            // RICO tier (case weight 12): every 3rd day a seizure + the seizure record.
            GameManager rico = NewGame();
            Assert.IsTrue(rico.TryBuyBusiness("redmesa_card_room", 0).success);
            Assert.IsTrue(rico.TryBuyBusiness("ashford_spur", 0).success); // lifts the dirty cap
            rico.AddDirtyCash(1000);
            for (int i = 1; i <= 5; i++) CaseFileRules.AddEvidence(rico.State, _cfg, CaseFileRules.EvidenceIdFor(i), 7);
            Assert.AreEqual(LawTiers.RicoTaskForce, LawTierRules.TierFor(rico.State, Slice.CityB, _cfg, _catalog));
            Assert.AreEqual(0, LawTierRules.ProcessRollover(rico.State, _cfg, _catalog, 24), "day 2: no RICO action");
            Assert.AreEqual(1000, rico.State.player.dirtyCash);
            int ricoEvents = LawTierRules.ProcessRollover(rico.State, _cfg, _catalog, 48); // day 3
            Assert.AreEqual(1, ricoEvents);
            Assert.AreEqual(1000 - (int)(1000 * _cfg.lawTierRicoSeizureFraction), rico.State.player.dirtyCash, "1000 - 5% = 950");
            Assert.AreEqual(0, LawTierRules.ProcessRollover(rico.State, _cfg, _catalog, 72), "day 4: no RICO action");
            Assert.IsTrue(HasLog(rico.State, WorldEventTypes.RicoSeizure, "RICO Task Force seizure"));
            Assert.IsTrue(CaseFileRules.HasEvidence(rico.State, "ev_07"), "the seizure record is filed");
        }

        [Test]
        public void LawTier_StateTroopers_RaiseConvoyRisk_AndInspectionChance()
        {
            GameManager gm = NewGame();
            CityState ash = gm.State.FindCity(Slice.Ashford);
            float baseRisk = ConvoyRules.RouteRisk(gm.State, _catalog, _cfg, Slice.Ashford, Slice.CityB);
            Assert.AreEqual(0.10f, baseRisk, 1e-5f, "weigh station risk only at heat 0");
            float baseChance = WeighStationRules.InspectionChance(gm.State, _cfg, Slice.Ashford, Slice.CityB, 20);
            Assert.AreEqual(0.25f, baseChance, 1e-5f);
            ash.heat = 80; // 3 stars -> state_troopers
            Assert.AreEqual(LawTiers.StateTroopers, LawTierRules.TierFor(gm.State, Slice.Ashford, _cfg, _catalog));
            Assert.AreEqual(0.20f, ConvoyRules.RouteRisk(gm.State, _catalog, _cfg, Slice.Ashford, Slice.CityB), 1e-5f, "0.10 + 0.10 troopers");
            Assert.AreEqual(0.35f, WeighStationRules.InspectionChance(gm.State, _cfg, Slice.Ashford, Slice.CityB, 20), 1e-5f, "0.25 + 0.10 troopers");
            // Destination-side troopers also raise the inspection chance.
            ash.heat = 0;
            gm.State.FindCity(Slice.CityB).heat = 80;
            Assert.AreEqual(0.35f, WeighStationRules.InspectionChance(gm.State, _cfg, Slice.Ashford, Slice.CityB, 20), 1e-5f);
        }

        // ------------------------------------------------------------------ 5. RICO case file

        [Test]
        public void CaseFile_Weights_AddEvidence_DeDupes_AndEvents()
        {
            Assert.AreEqual(10, _cfg.evidenceWeights.Count);
            int sum = 0;
            for (int i = 0; i < _cfg.evidenceWeights.Count; i++) sum += _cfg.evidenceWeights[i];
            Assert.AreEqual(20, sum, "evidence weights total 20");
            Assert.AreEqual("ev_01", CaseFileRules.EvidenceIdFor(1));
            Assert.AreEqual("ev_10", CaseFileRules.EvidenceIdFor(10));
            Assert.AreEqual(1, CaseFileRules.IndexOf("ev_01"));
            Assert.AreEqual(10, CaseFileRules.IndexOf("ev_10"));
            Assert.AreEqual(0, CaseFileRules.IndexOf("ev_11"));
            Assert.AreEqual(3, CaseFileRules.WeightOf("ev_01", _cfg));
            Assert.AreEqual(1, CaseFileRules.WeightOf("ev_09", _cfg));
            Assert.AreEqual(0, CaseFileRules.WeightOf("nope", _cfg));

            GameManager gm = NewGame();
            Assert.AreEqual(0, gm.CaseWeight);
            Assert.AreEqual("ev_01", CaseFileRules.AddNextUnfiled(gm.State, _cfg, 7));
            Assert.IsTrue(CaseFileRules.HasEvidence(gm.State, "ev_01"));
            Assert.IsFalse(CaseFileRules.AddEvidence(gm.State, _cfg, "ev_01", 8), "de-dupes");
            Assert.IsTrue(CaseFileRules.AddEvidence(gm.State, _cfg, "ev_04", 9));
            Assert.AreEqual(3 + 3, gm.CaseWeight, "ev_01 (3) + ev_04 (3)");
            FileAllEvidence(gm);
            Assert.AreEqual(10, gm.CaseFile.Count);
            Assert.AreEqual(20, CaseFileRules.TotalWeight(gm.State), "all ten nodes weigh 20");
            Assert.IsFalse(CaseFileRules.AddEvidence(gm.State, _cfg, "ev_11", 10), "unknown node rejected");
            Assert.AreEqual("", CaseFileRules.AddNextUnfiled(gm.State, _cfg, 10), "all ten filed");
            Assert.IsTrue(HasLog(gm.State, WorldEventTypes.EvidenceFiled, "ev_01"));
            Assert.AreEqual(10, gm.State.log.FindAll(e => e.type == WorldEventTypes.EvidenceFiled).Count, "one EvidenceFiled event per node");
        }

        [Test]
        public void CaseFile_DismissEvidence_CostAndJudgeDiscount()
        {
            GameManager gm = NewGame();
            Assert.IsFalse(gm.TryDismissEvidence("ev_03").success, "not in the case file");
            CaseFileRules.AddEvidence(gm.State, _cfg, "ev_03", 7);
            Assert.AreEqual(150, CaseFileRules.DismissCost(gm.State, _cfg, _catalog));
            CoreResult poor = gm.TryDismissEvidence("ev_03");
            Assert.IsFalse(poor.success);
            Assert.IsTrue(poor.error.Contains("insufficient clean cash"), poor.error);
            gm.AddCleanCash(200);
            Assert.IsTrue(gm.TryDismissEvidence("ev_03").success);
            Assert.AreEqual(100, gm.State.player.cleanCash, "50 + 200 - 150");
            Assert.IsFalse(CaseFileRules.HasEvidence(gm.State, "ev_03"));
            Assert.IsTrue(HasLog(gm.State, WorldEventTypes.EvidenceDismissed, "ev_03"));
            Assert.IsFalse(gm.TryDismissEvidence("ev_03").success, "already dismissed");

            CaseFileRules.AddEvidence(gm.State, _cfg, "ev_02", 8);
            SetFriendly(gm.State.FindCity(Slice.Ashford), PillarIds.Judge);
            Assert.AreEqual(75, CaseFileRules.DismissCost(gm.State, _cfg, _catalog), "friendly judge halves the cost");
            gm.AddCleanCash(100);
            Assert.IsTrue(gm.TryDismissEvidence("ev_02").success);
            Assert.AreEqual(125, gm.State.player.cleanCash, "100 + 100 - 75");
        }

        [Test]
        public void CaseFile_Sources_Undercover_Jail_Wiretap_Pillar_And_Intercept()
        {
            // undercover buyer caught -> ev_02
            GameManager gm = NewGame();
            gm.State.FindCity(Slice.Ashford).undercoverUntilTick = 30;
            Assert.IsTrue(gm.AddProductUnits("herb", 1.0f, null, 1).success);
            BottleStock unit;
            Assert.IsTrue(gm.TryTakeBottle(out unit).success);
            Assert.IsTrue(gm.Sell(unit.ToMixedBatch()).success);
            Assert.IsTrue(CaseFileRules.HasEvidence(gm.State, "ev_02"), "undercover sale files ev_02");

            // jail booking -> ev_10
            GameManager jailed = NewGame();
            Assert.IsTrue(jailed.TryBuyBusiness("ashford_spur", 0).success);
            jailed.State.FindCity(Slice.Ashford).heat = 80;
            LawRules.ProcessRollover(jailed.State, _cfg, _catalog, 24);
            Assert.IsTrue(CaseFileRules.HasEvidence(jailed.State, "ev_10"), "jail booking files ev_10");

            // wiretap expiry -> ev_01; friendly pillar receipts -> ev_06
            GameManager roll = NewGame();
            CityState ash = roll.State.FindCity(Slice.Ashford);
            ash.wiretapUntilTick = 24;
            SetFriendly(roll.State.FindCity(Slice.CityB), PillarIds.Mayor);
            Assert.AreEqual(2, CaseFileRules.RolloverSources(roll.State, _cfg, _catalog, 24));
            Assert.IsTrue(CaseFileRules.HasEvidence(roll.State, "ev_01"), "expired wiretap -> transcript");
            Assert.IsTrue(CaseFileRules.HasEvidence(roll.State, "ev_06"), "friendly pillar -> bribe receipts");
            Assert.AreEqual(0L, ash.wiretapUntilTick, "the expired wiretap is cleared");
            Assert.AreEqual(0, CaseFileRules.RolloverSources(roll.State, _cfg, _catalog, 48), "nothing twice");

            // intercepted convoy -> ev_03
            GameManager convoy = NewGame();
            RouteData route = _catalog.FindRoute(Slice.Ashford, Slice.CityB);
            route.baseInterdictionRisk = 1.0f;
            route.weighStations.Clear();
            BottleStocks.Add(convoy.State.FindCity(Slice.Ashford).crate, "herb", 100, 2);
            Assert.IsTrue(convoy.TryDispatchConvoy(Slice.Ashford, Slice.CityB, "herb", 2).success);
            convoy.AdvanceTicks(2);
            Assert.IsTrue(CaseFileRules.HasEvidence(convoy.State, "ev_03"), "intercepted convoy -> manifest");
        }

        // ------------------------------------------------------------------ 6. Endings

        [Test]
        public void Ending_Untouchable_EveryCityControlled_BelowWeightThreshold()
        {
            GameManager gm = NewGame();
            for (int i = 0; i < gm.State.cities.Count; i++) gm.State.cities[i].ownerFactionId = OwnerIds.Player;
            Assert.IsTrue(EndingRules.ControlsEveryCity(gm.State));
            string ending = EndingRules.Evaluate(gm.State, _cfg, _catalog, 96);
            Assert.AreEqual(Endings.Untouchable, ending);
            Assert.AreEqual("ending_untouchable", gm.State.player.runOutcome);
            Assert.IsTrue(RunOutcomes.IsOver(gm.State.player.runOutcome), "an ending is terminal");
            Assert.IsTrue(RunOutcomes.IsEnding(gm.State.player.runOutcome));
            Assert.AreEqual(EndingRules.ReasonUntouchable, gm.State.player.runOutcomeReason);
            Assert.IsTrue(HasLog(gm.State, WorldEventTypes.EndingReached, "Untouchable"));
            Assert.AreEqual("", EndingRules.Evaluate(gm.State, _cfg, _catalog, 97), "no second ending");
            // Any city not player-owned -> no ending.
            GameManager partial = NewGame();
            partial.State.cities[0].ownerFactionId = OwnerIds.Player;
            Assert.AreEqual("", EndingRules.Evaluate(partial.State, _cfg, _catalog, 96));
            Assert.AreEqual(RunOutcomes.InProgress, partial.State.player.runOutcome);
        }

        [Test]
        public void Ending_Fall_CaseWeight18_WithRicoTier_BeatsEverything()
        {
            GameManager gm = NewGame();
            for (int i = 0; i < gm.State.cities.Count; i++) gm.State.cities[i].ownerFactionId = OwnerIds.Player;
            gm.State.player.finaleComplete = true;
            gm.State.player.totalLaundered = 50000; // kingpin would also qualify
            FileAllEvidence(gm); // 20 >= 18
            Assert.AreEqual(20, gm.CaseWeight);
            string ending = EndingRules.Evaluate(gm.State, _cfg, _catalog, 96);
            Assert.AreEqual(Endings.Fall, ending, "fall outranks kingpin/untouchable");
            Assert.AreEqual("ending_fall", gm.State.player.runOutcome);
            Assert.AreEqual(EndingRules.ReasonFall, gm.State.player.runOutcomeReason);
            Assert.IsTrue(HasLog(gm.State, WorldEventTypes.EndingReached, "Fall"));
            Assert.AreEqual("", EndingRules.OutcomeFor(NewGame().State, _cfg, _catalog), "fresh game has no ending");
        }

        [Test]
        public void Ending_Kingpin_FinaleComplete_WithShellsOrLaunderedTotal()
        {
            BalanceConfig cfg = QuietConfig();
            GameManager gm = NewGame(cfg);
            Assert.AreEqual("", EndingRules.OutcomeFor(gm.State, cfg, _catalog), "not at finale");
            gm.State.player.finaleComplete = true;
            Assert.AreEqual("", EndingRules.OutcomeFor(gm.State, cfg, _catalog), "finale but no shells and little laundered");
            gm.State.player.totalLaundered = cfg.endingKingpinLaunderTotal;
            Assert.AreEqual(Endings.Kingpin, EndingRules.OutcomeFor(gm.State, cfg, _catalog), "totalLaundered threshold");
            Assert.AreEqual(Endings.Kingpin, EndingRules.Evaluate(gm.State, cfg, _catalog, 200));
            Assert.AreEqual("ending_kingpin", gm.State.player.runOutcome);
            Assert.AreEqual(EndingRules.ReasonKingpin, gm.State.player.runOutcomeReason);
            Assert.IsTrue(HasLog(gm.State, WorldEventTypes.EndingReached, "Kingpin"));

            // Two shells also qualify (without the laundering total), through the GameManager claim.
            GameManager shells = NewGame(cfg);
            shells.AddCleanCash(2000);
            Assert.IsTrue(shells.TryFormShell(Slice.Ashford, "corner_store").success);
            Assert.IsTrue(shells.TryFormShell(Slice.CityB, "corner_store").success);
            shells.State.player.finaleComplete = true;
            Assert.AreEqual(Endings.Kingpin, EndingRules.OutcomeFor(shells.State, cfg, _catalog), "2 shells at the finale");
        }

        [Test]
        public void Ending_Ghost_TryWalkAway_Requires5000Dirty_AndRaisesRunEnded()
        {
            using (EventRecorder rec = new EventRecorder())
            {
                GameManager gm = NewGame();
                Assert.IsFalse(gm.TryWalkAway().success, "no dirty cash");
                Assert.IsTrue(gm.TryBuyBusiness("ashford_spur", 0).success);
                gm.AddDirtyCash(4000);
                CoreResult poor = gm.TryWalkAway();
                Assert.IsFalse(poor.success);
                Assert.IsTrue(poor.error.Contains("insufficient dirty cash"), poor.error);
                gm.AddDirtyCash(1000);
                Assert.AreEqual(5000, gm.State.player.dirtyCash);
                rec.RunEndedCount = 0;
                CoreResult ok = gm.TryWalkAway();
                Assert.IsTrue(ok.success, ok.error);
                Assert.AreEqual("ending_ghost", gm.State.player.runOutcome);
                Assert.AreEqual(EndingRules.ReasonGhost, gm.State.player.runOutcomeReason);
                Assert.IsTrue(RunOutcomes.IsOver(gm.State.player.runOutcome));
                Assert.IsTrue(HasLog(gm.State, WorldEventTypes.EndingReached, "Ghost"));
                Assert.AreEqual(1, rec.RunEndedCount, "OnRunEnded raised once");
                Assert.AreEqual("ending_ghost", rec.LastOutcome);
                Assert.IsFalse(gm.TryWalkAway().success, "run already over");
            }
        }

        [Test]
        public void Endings_AreTerminal_ForRunOutcomesAndRunStateRules()
        {
            foreach (string ending in Endings.All)
            {
                Assert.IsTrue(RunOutcomes.IsEnding(ending), ending);
                Assert.IsTrue(RunOutcomes.IsOver(ending), ending);
                Assert.AreEqual(ending, RunOutcomes.Normalise(ending));
            }
            Assert.AreEqual(4, Endings.All.Length);
            Assert.AreEqual(Endings.Fall, RunOutcomes.EndingFall);
            GameManager gm = NewGame();
            gm.State.player.runOutcome = Endings.Ghost;
            Assert.IsFalse(RunStateRules.MarkWon(gm.State, "nope"), "an ending blocks Won");
            Assert.IsFalse(RunStateRules.MarkLost(gm.State, "nope"), "an ending blocks Lost");
            gm.State.player.strikes = 99;
            Assert.IsFalse(RunStateRules.EvaluateLoss(gm.State, _cfg), "no loss after an ending");
            Assert.AreEqual(Endings.Ghost, gm.State.player.runOutcome);
        }

        // ------------------------------------------------------------------ 7. Storylets

        [Test]
        public void Storylets_Seeded_Side01ToSide12_WithPreconditionsAndEffects()
        {
            Assert.AreEqual(12, _catalog.storylets.Count);
            for (int i = 1; i <= 12; i++)
            {
                string id = "side_" + (i < 10 ? "0" + i : i.ToString());
                StoryletData def = _catalog.FindStorylet(id);
                Assert.IsNotNull(def, id);
                Assert.IsTrue(def.preconditions.Count > 0, id + " preconditions");
                Assert.IsTrue(def.worldEffects.Count > 0, id + " worldEffects");
                Assert.IsTrue(def.priority > 0, id + " priority");
                // cooldownTicks is read in TICKS (24/day): -1 = once ever, else a 1.5-3 day cadence (36..72 ticks).
                Assert.IsTrue(def.cooldownTicks == -1 || (def.cooldownTicks >= 36 && def.cooldownTicks <= 72), id + " cooldownTicks " + def.cooldownTicks + " must be -1 or 36..72 ticks (not raw seconds)");
            }
            Assert.AreEqual(-1, _catalog.FindStorylet("side_13") == null ? -1 : 0);
        }

        [Test]
        public void Storylets_Director_OffersOneEligible_PriorityAndCooldown()
        {
            GameManager gm = NewGame();
            // Day 1 (tick 7): no storylet is eligible yet (side_01 needs day 3 and a site).
            gm.AdvanceTicks(24); // tick 31 (Day 2 07:00)
            Assert.AreEqual("", gm.PendingStoryletId, "nothing eligible on day 2");
            Assert.IsTrue(gm.TryBuyBusiness("ashford_spur", 0).success);
            gm.AdvanceTicks(17); // tick 48 = Day 3 00:00
            Assert.AreEqual(48L, gm.State.tickIndex);
            Assert.AreEqual("side_01", gm.PendingStoryletId, "day 3 + 1 site -> side_01 offered by the tick");
            Assert.IsTrue(HasLog(gm.State, WorldEventTypes.StoryletOffered, "side_01"));
            StoryletRecord record = StoryletRules.HistoryOf(gm.State.player, "side_01");
            Assert.IsNotNull(record);
            Assert.AreEqual(48L, record.lastFiredTick);
            Assert.IsFalse(StoryletRules.OffCooldown(gm.State.player, _catalog.FindStorylet("side_01"), 49), "cooldown 48 ticks (2 days)");
            Assert.IsTrue(StoryletRules.OffCooldown(gm.State.player, _catalog.FindStorylet("side_01"), 48 + 48));

            // Priority: among eligible storylets the higher priority wins (catalog order on ties).
            StoryletData low = new StoryletData { id = "test_low", priority = 1, preconditions = new List<string> { "day>=1" }, worldEffects = new List<string> { "dirty:+1" } };
            StoryletData high = new StoryletData { id = "test_high", priority = 99, preconditions = new List<string> { "day>=1" }, worldEffects = new List<string> { "dirty:+1" } };
            WorldCatalog custom = new WorldCatalog();
            custom.storylets.Add(low);
            custom.storylets.Add(high);
            GameManager pick = NewGame(_cfg, custom);
            Assert.AreEqual("test_high", StoryletDirector.Evaluate(pick.State, _cfg, custom, 7));
            Assert.AreEqual("test_high", pick.PendingStoryletId);
            Assert.AreEqual("", StoryletDirector.Evaluate(pick.State, _cfg, custom, 8), "a pending storylet blocks the next offer");

            // The 2-arg stub overload stays a no-op.
            GameManager stub = NewGame();
            StoryletDirector.Evaluate(stub.State, 500);
            Assert.AreEqual("", stub.PendingStoryletId);
        }

        [Test]
        public void Storylets_Resolve_ChoiceBranches_AndValidation()
        {
            GameManager gm = NewGame();
            Assert.IsFalse(gm.TryResolveStorylet("side_01", 0).success, "nothing pending yet");
            Assert.IsTrue(gm.TryBuyBusiness("ashford_spur", 0).success);
            gm.AdvanceTicks(41); // 7 -> 48
            Assert.AreEqual("side_01", gm.PendingStoryletId);
            int dirtyBefore = gm.State.player.dirtyCash;
            int respectBefore = gm.State.player.respect;
            CoreResult wrong = gm.TryResolveStorylet("side_02", 0);
            Assert.IsFalse(wrong.success);
            Assert.IsTrue(wrong.error.Contains("not pending"), wrong.error);
            CoreResult badChoice = gm.TryResolveStorylet("side_01", 2);
            Assert.IsFalse(badChoice.success);
            Assert.AreEqual("side_01", gm.PendingStoryletId, "failed attempts leave the pending storylet");
            CoreResult ok = gm.TryResolveStorylet("side_01", 0);
            Assert.IsTrue(ok.success, ok.error);
            Assert.AreEqual("", gm.PendingStoryletId, "resolved clears pending");
            Assert.AreEqual(dirtyBefore + 80, gm.State.player.dirtyCash, "choice 0: dirty +80");
            Assert.AreEqual(respectBefore, gm.State.player.respect, "choice 0 does not apply alt effects");
            Assert.IsTrue(HasLog(gm.State, WorldEventTypes.StoryletResolved, "side_01 (choice 0)"));

            // Choice 1 applies only the alt: effects.
            GameManager alt = NewGame();
            Assert.IsTrue(alt.TryBuyBusiness("ashford_spur", 0).success);
            alt.AdvanceTicks(41);
            Assert.AreEqual("side_01", alt.PendingStoryletId);
            int altDirty = alt.State.player.dirtyCash;
            int altRespect = alt.State.player.respect;
            Assert.IsTrue(alt.TryResolveStorylet("side_01", 1).success);
            Assert.AreEqual(altDirty, alt.State.player.dirtyCash, "choice 1 skips non-alt effects");
            Assert.AreEqual(altRespect + 2, alt.State.player.respect, "choice 1: alt respect +2");
        }

        [Test]
        public void Storylets_EffectGrammar_AllTokens()
        {
            GameManager gm = NewGame();
            StateHelper(gm, new[] { "clean:+50", "dirty:-9999", "heat:+15", "audit:+10", "respect:+5", "morale:-10", "grudge:-5", "standing:+20", "units:herb:+3", "evidence:ev_07", "unknown:+5" });
            Assert.AreEqual(100, gm.State.player.cleanCash, "50 + 50");
            Assert.AreEqual(0, gm.State.player.dirtyCash, "clamped at 0");
            Assert.AreEqual(15, gm.State.FindCity(Slice.Ashford).heat, "heat +15 on the current city");
            Assert.AreEqual(10, gm.State.FindCity(Slice.Ashford).auditHeat, "audit +10");
            Assert.AreEqual(_cfg.startRespect + 5, gm.State.player.respect);
            Assert.AreEqual(5, Nem(gm, "nem_01").grudge, "grudge 10 - 5");
            Assert.AreEqual(20, Nem(gm, "nem_01").standing);
            Assert.AreEqual(3, gm.CrateBottleCount(Slice.Ashford), "units:herb:+3 into the current city crate");
            Assert.IsTrue(CaseFileRules.HasEvidence(gm.State, "ev_07"), "evidence:ev_07 filed");
        }

        private void StateHelper(GameManager gm, string[] effects)
        {
            Assert.IsTrue(gm.TryHireLieutenant("lt_01", Slice.Ashford).success);
            gm.FindLieutenant("lt_01").morale = 60;
            for (int i = 0; i < effects.Length; i++) StoryletRules.ApplyEffect(gm.State, _cfg, _catalog, effects[i], 7);
        }

        [Test]
        public void Storylets_PreconditionGrammar_AllTokens()
        {
            GameManager gm = NewGame();
            WorldState s = gm.State;
            BalanceConfig c = _cfg;
            WorldCatalog cat = _catalog;
            Assert.IsTrue(StoryletRules.CheckPrecondition(s, c, cat, "day>=1", 7));
            Assert.IsFalse(StoryletRules.CheckPrecondition(s, c, cat, "day>=2", 7));
            Assert.IsFalse(StoryletRules.CheckPrecondition(s, c, cat, "sites>=1", 7));
            Assert.IsFalse(StoryletRules.CheckPrecondition(s, c, cat, "controls>=1", 7));
            Assert.IsTrue(StoryletRules.CheckPrecondition(s, c, cat, "dirty>=0", 7));
            Assert.IsFalse(StoryletRules.CheckPrecondition(s, c, cat, "dirty>=1", 7));
            Assert.IsTrue(StoryletRules.CheckPrecondition(s, c, cat, "clean>=50", 7));
            Assert.IsFalse(StoryletRules.CheckPrecondition(s, c, cat, "heat_any>=1", 7));
            Assert.IsFalse(StoryletRules.CheckPrecondition(s, c, cat, "audit_any>=1", 7));
            Assert.IsFalse(StoryletRules.CheckPrecondition(s, c, cat, "evidence>=1", 7));
            Assert.IsFalse(StoryletRules.CheckPrecondition(s, c, cat, "shells>=1", 7));
            Assert.IsFalse(StoryletRules.CheckPrecondition(s, c, cat, "crisis_resolved>=1", 7));
            Assert.IsFalse(StoryletRules.CheckPrecondition(s, c, cat, "lieutenant:connector", 7));
            Assert.IsFalse(StoryletRules.CheckPrecondition(s, c, cat, "trait:cool_hand", 7));
            Assert.IsFalse(StoryletRules.CheckPrecondition(s, c, cat, "nemesis_defeated>=1", 7));
            Assert.IsFalse(StoryletRules.CheckPrecondition(s, c, cat, "finale", 7));
            Assert.IsTrue(StoryletRules.CheckPrecondition(s, c, cat, "not_finale", 7));
            Assert.IsFalse(StoryletRules.CheckPrecondition(s, c, cat, "mystery>=1", 7), "unknown precondition fails closed");
            Assert.IsFalse(StoryletRules.CheckPrecondition(s, c, cat, "", 7));

            s.FindCity(Slice.Ashford).heat = 45;
            s.FindCity(Slice.Ashford).auditHeat = 7;
            s.player.cleanCash = 50;
            s.player.dirtyCash = 0;
            s.player.capturedCityIds.Add("millport");
            s.player.crisesResolved = 2;
            s.player.finaleComplete = true;
            s.player.shells.Add(new ShellState { tierId = "corner_store", cityId = Slice.Ashford });
            s.player.nemeses[0].defeated = true;
            s.player.lieutenants[2].status = LieutenantStatuses.Active; // lt_03 connector
            s.player.underlings.Add(new UnderlingAssignment("rosa", Slice.Ashford));
            CaseFileRules.AddEvidence(s, c, "ev_01", 7);
            Assert.IsTrue(StoryletRules.CheckPrecondition(s, c, cat, "heat_any>=40", 7));
            Assert.IsTrue(StoryletRules.CheckPrecondition(s, c, cat, "audit_any>=7", 7));
            Assert.IsTrue(StoryletRules.CheckPrecondition(s, c, cat, "controls>=1", 7));
            Assert.IsTrue(StoryletRules.CheckPrecondition(s, c, cat, "crisis_resolved>=2", 7));
            Assert.IsTrue(StoryletRules.CheckPrecondition(s, c, cat, "lieutenant:connector", 7));
            Assert.IsFalse(StoryletRules.CheckPrecondition(s, c, cat, "lieutenant:driver", 7));
            Assert.IsTrue(StoryletRules.CheckPrecondition(s, c, cat, "trait:green_thumb", 7), "recruited underling trait");
            Assert.IsTrue(StoryletRules.CheckPrecondition(s, c, cat, "nemesis_defeated>=1", 7));
            Assert.IsTrue(StoryletRules.CheckPrecondition(s, c, cat, "shells>=1", 7));
            Assert.IsTrue(StoryletRules.CheckPrecondition(s, c, cat, "evidence>=3", 7));
            Assert.IsTrue(StoryletRules.CheckPrecondition(s, c, cat, "finale", 7));
            Assert.IsFalse(StoryletRules.CheckPrecondition(s, c, cat, "not_finale", 7));
        }

        [Test]
        public void Storylets_Cooldown_OnceRepeatableAndTimed()
        {
            WorldCatalog custom = new WorldCatalog();
            custom.storylets.Add(new StoryletData { id = "once", priority = 3, cooldownTicks = -1, preconditions = new List<string> { "day>=1" }, worldEffects = new List<string> { "dirty:+1" } });
            custom.storylets.Add(new StoryletData { id = "timed", priority = 1, cooldownTicks = 100, preconditions = new List<string> { "day>=1" }, worldEffects = new List<string> { "dirty:+1" } });
            GameManager gm = NewGame(_cfg, custom);
            Assert.AreEqual("once", StoryletDirector.Evaluate(gm.State, _cfg, custom, 7));
            Assert.IsTrue(gm.TryResolveStorylet("once", 0).success);
            Assert.AreEqual("timed", StoryletDirector.Evaluate(gm.State, _cfg, custom, 8), "once-firing storylet is never offered again");
            Assert.IsTrue(gm.TryResolveStorylet("timed", 0).success);
            Assert.AreEqual("", StoryletDirector.Evaluate(gm.State, _cfg, custom, 50), "timed storylet on cooldown");
            Assert.AreEqual("timed", StoryletDirector.Evaluate(gm.State, _cfg, custom, 108), "eligible again at lastFired + 100");
            Assert.AreEqual("timed", gm.PendingStoryletId);

            // A settled run never offers storylets.
            GameManager over = NewGame();
            over.State.player.runOutcome = Endings.Fall;
            Assert.AreEqual("", StoryletDirector.Evaluate(over.State, _cfg, _catalog, 500));
        }

        // ------------------------------------------------------------------ 8/9. Districts + finale

        [Test]
        public void Districts_28AcrossEightCities_EverySitePlaced_NoOrphans()
        {
            int total = 0;
            for (int i = 0; i < _catalog.cities.Count; i++)
            {
                CityData city = _catalog.cities[i];
                Assert.IsTrue(city.districts.Count >= 3, city.id + " has at least 3 districts");
                total += city.districts.Count;
                for (int s = 0; s < city.businessSites.Count; s++)
                {
                    BusinessSiteData site = _catalog.FindSite(city.businessSites[s]);
                    Assert.IsNotNull(site, city.id + " site " + city.businessSites[s]);
                    bool found = false;
                    for (int d = 0; d < city.districts.Count; d++)
                    {
                        if (city.districts[d].id == site.districtId) { found = true; break; }
                    }
                    Assert.IsTrue(found, "orphan site " + site.siteId + " in " + city.id + " (districtId '" + site.districtId + "')");
                }
            }
            Assert.IsTrue(total >= 24, "at least 24 districts, found " + total);
            Assert.AreEqual(28, total, "4+4+4+3+3+3+3+4");
            Assert.AreEqual(4, _catalog.FindCity("new_york").districts.Count);
            Assert.AreEqual(4, _catalog.FindCity("new_york").businessSites.Count);
            Assert.AreEqual("subway_row", _catalog.FindSite("new_york_protection").districtId);

            GameManager gm = NewGame();
            for (int i = 0; i < gm.State.cities.Count; i++)
            {
                CityState cs = gm.State.cities[i];
                Assert.AreEqual(_catalog.FindCity(cs.cityId).districts.Count, cs.districtTurf.Count, cs.cityId + " district turf seeded");
            }
            Assert.AreEqual(28, gm.State.FindCity("new_york").districtTurf.Count + 24);
            Assert.AreEqual(0, DistrictRules.EnsureDistricts(gm.State.FindCity(Slice.Ashford), _catalog.FindCity(Slice.Ashford), OwnerIds.Neutral), "idempotent");
        }

        [Test]
        public void Finale_Quests_Chain_And_FinaleFlag()
        {
            GameManager gm = NewGame();
            QuestState q1 = QuestRules.Find(gm.State.player.quests, "q_finale_1");
            Assert.IsNotNull(q1, "q_finale_1 seeded");
            Assert.AreEqual("q_finale_1", gm.Quests[8].questId, "finale chain follows the 8 faction quests");
            Assert.AreEqual(QuestStates.Active, q1.state);
            Assert.AreEqual(QuestStates.Locked, QuestRules.Find(gm.State.player.quests, "q_finale_2").state);
            Assert.AreEqual(QuestStates.Locked, QuestRules.Find(gm.State.player.quests, "q_finale_4").state);
            Assert.IsTrue(QuestRules.IsFinaleDef(QuestRules.FindDef(_catalog, "q_finale_1")), "finale defs are faction-less (FactionId \"\")");
            Assert.IsFalse(QuestRules.IsFinaleDef(QuestRules.FindDef(_catalog, "q_reds_1")), "faction quests carry their faction id");
            Assert.AreEqual(4, QuestRules.FinaleDefs(_catalog).Count, "FinaleDefs returns q_finale_1..4 in order");
            Assert.AreEqual("q_finale_1", QuestRules.FinaleDefs(_catalog)[0].Id);
            Assert.AreEqual("q_finale_4", QuestRules.FinaleDefs(_catalog)[3].Id);

            // q_finale_1: control 4 cities (TryClaimQuest re-evaluates first).
            gm.State.player.capturedCityIds.AddRange(new[] { Slice.Ashford, Slice.CityB, "millport", "st_jude" });
            int cleanBefore = gm.State.player.cleanCash;
            Assert.IsTrue(gm.TryClaimQuest("q_finale_1").success, "4 cities completes then claims q_finale_1");
            Assert.AreEqual(cleanBefore + 500, gm.State.player.cleanCash, "+$500 clean");
            Assert.AreEqual(QuestStates.Active, QuestRules.Find(gm.State.player.quests, "q_finale_2").state);

            // q_finale_2: control 6 cities.
            gm.State.player.capturedCityIds.Add("timberline");
            gm.State.player.capturedCityIds.Add("cedar_crest");
            Assert.IsTrue(gm.TryClaimQuest("q_finale_2").success, "6 cities completes q_finale_2");
            Assert.AreEqual(QuestStates.Completed, QuestRules.Find(gm.State.player.quests, "q_finale_3").state, "weight 0 < 18 completes q_finale_3 in the same evaluation");

            // q_finale_3: case weight < 18 (weight is 0 here).
            Assert.AreEqual(0, gm.CaseWeight);
            Assert.IsTrue(gm.TryClaimQuest("q_finale_3").success, "weight 0 < 18");
            Assert.AreEqual(QuestStates.Active, QuestRules.Find(gm.State.player.quests, "q_finale_4").state);
            Assert.IsFalse(gm.State.player.finaleComplete, "finale flag only on q_finale_4");
            Assert.IsFalse(QuestRules.OwnsLastLadderHq(gm.State, _catalog), "no New York HQ yet");

            // q_finale_4: own the HQ of the last ladder city.
            Assert.IsFalse(gm.TryClaimQuest("q_finale_4").success, "not owned yet");
            Assert.IsTrue(gm.TryBuyBusiness("new_york_hq", 0).success);
            Assert.IsTrue(QuestRules.OwnsLastLadderHq(gm.State, _catalog));
            CoreResult claimFinale = gm.TryClaimQuest("q_finale_4");
            Assert.IsTrue(claimFinale.success, claimFinale.error);
            Assert.IsTrue(gm.FinaleComplete, "claiming q_finale_4 sets finaleComplete");
            Assert.IsTrue(HasLog(gm.State, WorldEventTypes.QuestCompleted, "Finale: The last city"));
            Assert.AreEqual("", QuestRules.NextQuestId(QuestRules.FindDef(_catalog, "q_finale_4")), "no step after the finale");
        }

        [Test]
        public void Finale_Quest3_Fails_WhenCaseWeightReaches18()
        {
            GameManager gm = NewGame();
            gm.State.player.capturedCityIds.AddRange(new[] { Slice.Ashford, Slice.CityB, "millport", "st_jude", "timberline", "cedar_crest" });
            Assert.IsTrue(gm.TryClaimQuest("q_finale_1").success);
            FileAllEvidence(gm); // weight 20 >= 18 before q_finale_2 is claimed, so q_finale_3 never completes
            Assert.IsTrue(gm.TryClaimQuest("q_finale_2").success);
            QuestRules.Evaluate(gm.State, _cfg, _catalog);
            QuestState q3 = QuestRules.Find(gm.State.player.quests, "q_finale_3");
            Assert.AreEqual(0, q3.progress, "weight 20 is not under 18");
            Assert.AreNotEqual(QuestStates.Completed, q3.state);
            Assert.IsFalse(gm.TryClaimQuest("q_finale_3").success, "cannot claim q_finale_3 with a heavy case");
        }

        // ------------------------------------------------------------------ 10. Mod API

        [Test]
        public void ModApplier_AddsUnknownIds_OverridesInPlace_BaseUntouched()
        {
            WorldCatalog baseCatalog = _catalog;
            int baseProducts = baseCatalog.products.Count;
            int bourbonIndex = -1;
            for (int i = 0; i < baseCatalog.products.Count; i++) if (baseCatalog.products[i].id == Slice.ProductBourbon) bourbonIndex = i;
            Assert.IsTrue(bourbonIndex >= 0);

            ModPack pack = new ModPack { id = "mod.test", displayName = "Test Mod", version = "1.0" };
            pack.products.Add(new ProductData { id = Slice.ProductBourbon, displayName = "Mod Bourbon", baseCost = 12, baseValue = 99, maxIngredients = 3 });
            pack.products.Add(new ProductData { id = "mod_cola", displayName = "Mod Cola", baseCost = 5, baseValue = 21, maxIngredients = 2, harvestQuality = true });
            pack.cities.Add(new CityData { id = "mod_city", displayName = "Mod City", unlockLevel = 9 });
            pack.sites.Add(new BusinessSiteData { siteId = "mod_site", cityId = "mod_city", kind = "diner", incomePerTick = 3, integrityMax = 100 });
            pack.effects.Add(new EffectData { id = "sparkling", displayName = "Mod Sparkling", durationSec = 30f });
            pack.mutations.Add(new MutationRuleData { baseEffectId = "sparkling", ingredientId = "mod_cola", resultingEffectId = "sparkling", crazeWeight = 0.5f });
            pack.storylets.Add(new StoryletData { id = "mod_story", priority = 5, worldEffects = new List<string> { "dirty:+1" } });
            pack.crises.Add(new CrisisData { id = "mod_crisis", title = "Mod Crisis" });

            WorldCatalog result = ModApplier.Apply(baseCatalog, new List<ModPack> { pack });

            // Add: unknown ids appended at the end in pack order.
            Assert.AreEqual(baseProducts + 1, result.products.Count);
            Assert.AreEqual("mod_cola", result.products[result.products.Count - 1].id);
            Assert.AreEqual("Mod Cola", result.FindProduct("mod_cola").displayName);
            Assert.IsNotNull(result.FindCity("mod_city"));
            Assert.IsNotNull(result.FindSite("mod_site"));
            Assert.IsNotNull(result.FindEffect("sparkling"));
            Assert.AreEqual(0.5f, result.FindMutationRule("sparkling", "mod_cola").crazeWeight, 1e-6f);
            Assert.IsNotNull(result.FindStorylet("mod_story"));
            Assert.IsNotNull(result.FindCrisis("mod_crisis"));
            // Override in place: same index, fields from the mod.
            Assert.AreEqual(bourbonIndex, result.products.IndexOf(result.FindProduct(Slice.ProductBourbon)));
            Assert.AreEqual("Mod Bourbon", result.FindProduct(Slice.ProductBourbon).displayName);
            Assert.AreEqual(99, result.FindProduct(Slice.ProductBourbon).baseValue);
            Assert.AreEqual("Mod Sparkling", result.FindEffect("sparkling").displayName);
            // No deletions: everything from the base is still there.
            Assert.IsNotNull(result.FindProduct("herb"));
            Assert.IsNotNull(result.FindCity("new_york"));
            Assert.AreEqual(baseCatalog.cities.Count + 1, result.cities.Count);
            Assert.AreEqual(baseCatalog.storylets.Count + 1, result.storylets.Count);

            // Base catalog is untouched (lists and entries).
            Assert.AreEqual(baseProducts, baseCatalog.products.Count);
            Assert.AreEqual("Small-Batch Bourbon", baseCatalog.FindProduct(Slice.ProductBourbon).displayName);
            Assert.AreEqual(18, baseCatalog.FindProduct(Slice.ProductBourbon).baseValue);
            Assert.IsNull(baseCatalog.FindProduct("mod_cola"));
            Assert.IsNull(baseCatalog.FindCity("mod_city"));
            Assert.AreEqual("Sparkling", baseCatalog.FindEffect("sparkling").displayName);
            Assert.AreEqual(baseCatalog.cities.Count, baseCatalog.cities.Count);
            // Deep copy: mutating the result never leaks into the base.
            result.FindProduct(Slice.ProductBourbon).displayName = "Mutated";
            result.FindCity("new_york").displayName = "Mutated";
            Assert.AreEqual("Small-Batch Bourbon", baseCatalog.FindProduct(Slice.ProductBourbon).displayName);
            Assert.AreEqual("New York", baseCatalog.FindCity("new_york").displayName);
            Assert.AreNotSame(baseCatalog.products, result.products);
        }

        [Test]
        public void ModApplier_Deterministic_Idempotent_LaterPackWins()
        {
            ModPack first = new ModPack { id = "a", displayName = "A", version = "1" };
            first.products.Add(new ProductData { id = "mod_x", displayName = "X from A", baseValue = 11 });
            ModPack second = new ModPack { id = "b", displayName = "B", version = "1" };
            second.products.Add(new ProductData { id = "mod_x", displayName = "X from B", baseValue = 22 });
            second.products.Add(new ProductData { id = "mod_y", displayName = "Y from B", baseValue = 33 });
            List<ModPack> mods = new List<ModPack> { first, second };

            WorldCatalog once = ModApplier.Apply(_catalog, mods);
            WorldCatalog twice = ModApplier.Apply(once, mods);
            WorldCatalog again = ModApplier.Apply(_catalog, mods);
            Assert.AreEqual(_catalog.products.Count + 2, once.products.Count, "mod_x + mod_y appended once");
            Assert.AreEqual("X from B", once.FindProduct("mod_x").displayName, "the later pack wins");
            Assert.AreEqual(22, once.FindProduct("mod_x").baseValue);
            Assert.AreEqual(once.products.Count, twice.products.Count, "re-applying does not append duplicates");
            Assert.AreEqual(_catalog.products.Count + 2, twice.products.Count);
            Assert.AreEqual("X from B", twice.FindProduct("mod_x").displayName);
            for (int i = 0; i < once.products.Count; i++)
            {
                Assert.AreEqual(once.products[i].id, again.products[i].id, "deterministic order at " + i);
                Assert.AreEqual(once.products[i].displayName, twice.products[i].displayName, "idempotent at " + i);
            }
            // Null mods / empty list -> a deep copy equal to the base.
            WorldCatalog copy = ModApplier.Apply(_catalog, null);
            Assert.AreEqual(_catalog.products.Count, copy.products.Count);
            Assert.AreEqual(_catalog.cities.Count, copy.cities.Count);
            Assert.AreEqual(_catalog.nemeses.Count, copy.nemeses.Count);
            Assert.AreEqual(_catalog.storylets.Count, copy.storylets.Count);
            Assert.AreNotSame(_catalog.products[0], copy.products[0]);
            // CloneCatalog deep-copies every list.
            WorldCatalog clone = ModApplier.CloneCatalog(_catalog);
            Assert.AreNotSame(_catalog.cities[0], clone.cities[0]);
            Assert.AreNotSame(_catalog.nemeses[0], clone.nemeses[0]);
            Assert.AreNotSame(_catalog.sites[0], clone.sites[0]);
            Assert.AreEqual(_catalog.sites.Count, clone.sites.Count);
            Assert.AreEqual(_catalog.ingredients.Count, clone.ingredients.Count);
        }

        [Test]
        public void SliceWon_DoesNotBlockLadder_StoryletsEndingsWalkAwayAndCityControl()
        {
            // A Won run (first tribute paid, the slice win) must not close the L8-L10 ladder:
            // storylets keep firing, some endings (walk-away, untouchable/kingpin/fall) can still
            // resolve, and end-of-tick city control keeps being evaluated (only Lost and the
            // endings freeze the ladder - RunOutcomes.IsLadderClosed).
            WorldCatalog custom = new WorldCatalog();
            custom.storylets.Add(new StoryletData { id = "test_won", priority = 1, preconditions = new List<string> { "day>=1" }, worldEffects = new List<string> { "dirty:+1" } });
            GameManager gm = NewGame(_cfg, custom);
            gm.State.player.runOutcome = RunOutcomes.Won;
            gm.State.player.runOutcomeReason = RunStateRules.WinReasonTribute;
            Assert.AreEqual("test_won", StoryletDirector.Evaluate(gm.State, _cfg, custom, 48), "a Won run still offers storylets");
            gm.State.player.pendingStoryletId = "";
            gm.State.player.runOutcome = RunOutcomes.Lost;
            Assert.AreEqual("", StoryletDirector.Evaluate(gm.State, _cfg, custom, 49), "a Lost run offers nothing");
            gm.State.player.runOutcome = Endings.Fall;
            Assert.AreEqual("", StoryletDirector.Evaluate(gm.State, _cfg, custom, 50), "an ending offers nothing");
            Assert.IsTrue(RunOutcomes.IsLadderClosed(RunOutcomes.Lost));
            Assert.IsTrue(RunOutcomes.IsLadderClosed(Endings.Ghost));
            Assert.IsFalse(RunOutcomes.IsLadderClosed(RunOutcomes.InProgress));
            Assert.IsFalse(RunOutcomes.IsLadderClosed(RunOutcomes.Won), "Won keeps the ladder open");

            // RunStateRules.Update keeps evaluating city control on a Won run: a city that drops below
            // the capture threshold flips back (city_lost) and the Won outcome never becomes Lost.
            GameManager won = NewGame();
            won.State.player.runOutcome = RunOutcomes.Won;
            won.State.player.capturedCityIds.Add(Slice.Ashford);
            CityState ash = won.State.FindCity(Slice.Ashford);
            for (int i = 0; i < ash.businesses.Count; i++) ash.businesses[i].owner = OwnerIds.Player;
            ash.ownerFactionId = OwnerIds.Player;
            // Knock the HQ's integrity to 0: CityControlRules flips a player-owned city's dead HQ
            // back to the rival and re-evaluates control (player no longer holds the HQ -> city lost).
            for (int i = 0; i < ash.businesses.Count; i++)
            {
                if (_catalog.FindSite(ash.businesses[i].siteId).isHQ) { ash.businesses[i].integrity = 0; break; }
            }
            RunStateRules.Update(won.State, _cfg, _catalog, 24);
            Assert.AreEqual(Slice.FactionReds, ash.ownerFactionId, "Update() still re-evaluates city control after Won (HQ lost -> city lost)");
            Assert.AreEqual(RunOutcomes.Won, won.State.player.runOutcome, "Won never flips to Lost");

            // Endings still evaluate on a Won run and replace Won as the terminal outcome.
            GameManager endingGm = NewGame();
            endingGm.State.player.runOutcome = RunOutcomes.Won;
            for (int i = 0; i < endingGm.State.cities.Count; i++) endingGm.State.cities[i].ownerFactionId = OwnerIds.Player;
            Assert.AreEqual(Endings.Untouchable, EndingRules.Evaluate(endingGm.State, _cfg, _catalog, 96), "a Won run can still resolve into an ending");
            Assert.AreEqual("ending_untouchable", endingGm.State.player.runOutcome);
            Assert.IsTrue(RunOutcomes.IsLadderClosed(endingGm.State.player.runOutcome));
            Assert.AreEqual("", EndingRules.Evaluate(endingGm.State, _cfg, _catalog, 97), "the ending is terminal");
            GameManager lostGm = NewGame();
            lostGm.State.player.runOutcome = RunOutcomes.Lost;
            for (int i = 0; i < lostGm.State.cities.Count; i++) lostGm.State.cities[i].ownerFactionId = OwnerIds.Player;
            Assert.AreEqual("", EndingRules.Evaluate(lostGm.State, _cfg, _catalog, 96), "Lost is terminal: no ending after Lost");

            // TryWalkAway works from a Won run too.
            GameManager ghost = NewGame();
            Assert.IsTrue(ghost.TryBuyBusiness("ashford_spur", 0).success);
            ghost.AddDirtyCash(_cfg.endingGhostDirtyCash);
            ghost.State.player.runOutcome = RunOutcomes.Won;
            ghost.State.player.runOutcomeReason = RunStateRules.WinReasonTribute;
            CoreResult walk = ghost.TryWalkAway();
            Assert.IsTrue(walk.success, walk.error);
            Assert.AreEqual("ending_ghost", ghost.State.player.runOutcome, "walking away after the slice win resolves ending_ghost");
            Assert.IsFalse(ghost.TryWalkAway().success, "an ending is terminal");
        }

        // ------------------------------------------------------------------ save / load / normalise

        [Test]
        public void SaveRoundTrip_V3_NewFields_DeepEqual()
        {
            MemorySaveStore store = new MemorySaveStore();
            SaveSystem saves = new SaveSystem(new FakeStateSerializer(), store);
            GameManager gm = NewGame();
            Assert.IsTrue(gm.TryBuyBusiness("ashford_spur", 0).success);
            gm.AddCleanCash(2000);
            Assert.IsTrue(gm.TryBeginSitDown("nem_02").success);
            Assert.IsTrue(gm.TrySitDownMove(SitDownMoves.DemandTribute).success);
            NemesisState n = Nem(gm, "nem_02");
            n.grudge = 33;
            n.standing = -12;
            n.coupProgress = 40;
            n.truceUntilTick = 120;
            gm.State.FindCity(Slice.CityB).heat = 75;
            gm.AddDirtyCash(300);
            Assert.IsTrue(gm.AddProductUnits("herb", 1.0f, null, 1).success);
            BottleStock unit;
            Assert.IsTrue(gm.TryTakeBottle(out unit).success);
            Assert.IsTrue(gm.Sell(unit.ToMixedBatch()).success);
            gm.AdvanceTicks(41); // -> tick 48 (side_01 offered: day 3, owns a site, no shells/evidence yet)
            Assert.AreEqual("side_01", gm.PendingStoryletId, "test setup: a storylet is pending");
            Assert.IsTrue(gm.TryFormShell(Slice.Ashford, "corner_store").success);
            CaseFileRules.AddEvidence(gm.State, _cfg, "ev_01", 48);
            CaseFileRules.AddEvidence(gm.State, _cfg, "ev_04", 48);
            gm.State.player.finaleComplete = true;
            gm.State.player.crisesResolved = 2;

            Assert.IsTrue(saves.Save(gm.State), saves.LastError);
            string text = store.Slots[SaveSystem.DefaultSlot];
            string[] keys =
            {
                "\"nemeses\":[", "\"sitDown\":{", "\"active\":true", "\"nemesisId\":\"nem_02\"", "\"shells\":[", "\"tierId\":\"corner_store\"",
                "\"caseFile\":[", "\"storyletHistory\":[", "\"pendingStoryletId\":\"side_01\"", "\"crisesResolved\":2", "\"finaleComplete\":true"
            };
            for (int i = 0; i < keys.Length; i++) Assert.IsTrue(text.Contains(keys[i]), "save text missing " + keys[i]);

            SaveLoadResult result = saves.Load();
            Assert.IsTrue(result.success, result.error);
            Assert.IsFalse(result.migrated);
            Assert.AreEqual(13, result.fromSchemaVersion);
            Assert.AreEqual(13, result.toSchemaVersion);
            Assert.AreEqual(StateSnapshot.Dump(gm.State), StateSnapshot.Dump(result.state), "v3 state round-trips deep-equal");
            Assert.AreEqual(6, result.state.player.nemeses.Count);
            Assert.AreEqual(37, result.state.player.nemeses[1].grudge, "grudge 33 + 2 grudge_keeper rollovers (tick 24 and 48)");
            Assert.IsTrue(result.state.player.sitDown.active);
            Assert.AreEqual(1, result.state.player.shells.Count);
            Assert.AreEqual(2, result.state.player.caseFile.Count);
            Assert.AreEqual("side_01", result.state.player.pendingStoryletId);
        }

        [Test]
        public void LoadGame_V2Save_MigratesAndFillsNemeses()
        {
            MemorySaveStore store = new MemorySaveStore();
            FakeStateSerializer serializer = new FakeStateSerializer();
            SaveSystem saves = new SaveSystem(serializer, store);
            GameManager gm = NewGame();
            Assert.IsTrue(gm.TryBuyBusiness("ashford_spur", 0).success);
            Assert.IsTrue(saves.Save(gm.State));

            serializer.PostCloneHook = delegate (WorldState s)
            {
                s.schemaVersion = 2;
                s.player.nemeses = null;
                s.player.sitDown = null;
                s.player.shells = null;
                s.player.caseFile = null;
                s.player.pendingStoryletId = null;
                s.player.storyletHistory = null;
                s.player.crisesResolved = -1;
                s.player.finaleComplete = false;
            };

            GameManager loaded = new GameManager(_cfg, _catalog, saves);
            SaveLoadResult result = loaded.LoadGame();
            Assert.IsTrue(result.success, result.error);
            Assert.IsTrue(result.migrated, "v2 -> v3 migration");
            Assert.AreEqual(2, result.fromSchemaVersion);
            Assert.AreEqual(13, result.toSchemaVersion);
            Assert.AreEqual(13, loaded.State.schemaVersion);
            Assert.AreEqual(6, loaded.Nemeses.Count, "nemeses seeded from the catalog on load");
            Assert.AreEqual("nem_01", loaded.Nemeses[0].id);
            Assert.IsNotNull(loaded.SitDown);
            Assert.IsFalse(loaded.SitDown.active);
            Assert.AreEqual(0, loaded.Shells.Count);
            Assert.AreEqual(0, loaded.CaseFile.Count);
            Assert.AreEqual(0, loaded.State.player.storyletHistory.Count);
            Assert.AreEqual("", loaded.PendingStoryletId);
            Assert.AreEqual(0, loaded.State.player.crisesResolved);
            Assert.IsFalse(loaded.FinaleComplete);
            Assert.AreEqual(12, loaded.Quests.Count, "quests (incl. finale) ensured");
        }

        [Test]
        public void Normalise_V3_RepairsNewFields()
        {
            WorldState state = new WorldState();
            state.player = new PlayerProgress();
            state.player.nemeses = new List<NemesisState>
            {
                null,
                new NemesisState { id = null, grudge = 999, standing = -999, coupProgress = 500, truceUntilTick = -5 }
            };
            state.player.sitDown = new SitDownState { round = 99, playerLeverage = -10, nemesisLeverage = 250, nemesisId = null, lastOutcome = null };
            state.player.shells = new List<ShellState> { null, new ShellState { tierId = null, cityId = null, formedTick = -1, audited = -2 } };
            state.player.caseFile = new List<CaseEvidence> { null, new CaseEvidence { id = null, weight = -3, tickAcquired = -1 } };
            state.player.storyletHistory = new List<StoryletRecord> { null, new StoryletRecord { storyletId = null, lastFiredTick = -4 } };
            state.player.pendingStoryletId = null;
            state.player.crisesResolved = -2;

            SaveMigration.Normalise(state);

            Assert.AreEqual(1, state.player.nemeses.Count);
            Assert.AreEqual("", state.player.nemeses[0].id);
            Assert.AreEqual(100, state.player.nemeses[0].grudge);
            Assert.AreEqual(-100, state.player.nemeses[0].standing);
            Assert.AreEqual(100, state.player.nemeses[0].coupProgress);
            Assert.AreEqual(0L, state.player.nemeses[0].truceUntilTick);
            Assert.AreEqual(5, state.player.sitDown.round);
            Assert.AreEqual(0, state.player.sitDown.playerLeverage);
            Assert.AreEqual(100, state.player.sitDown.nemesisLeverage);
            Assert.AreEqual("", state.player.sitDown.nemesisId);
            Assert.AreEqual(1, state.player.shells.Count);
            Assert.AreEqual("", state.player.shells[0].tierId);
            Assert.AreEqual(0L, state.player.shells[0].formedTick);
            Assert.AreEqual(0, state.player.shells[0].audited);
            Assert.AreEqual(1, state.player.caseFile.Count);
            Assert.AreEqual(0, state.player.caseFile[0].weight);
            Assert.AreEqual(1, state.player.storyletHistory.Count);
            Assert.AreEqual("", state.player.pendingStoryletId);
            Assert.AreEqual(0, state.player.crisesResolved);
        }

        // ------------------------------------------------------------------ determinism

        [Test]
        public void Determinism_1000Ticks_WithNemesesShellsAndStorylets()
        {
            string first = RunScenario();
            string second = RunScenario();
            Assert.AreEqual(first, second, "same state + same 1000 ticks -> identical world");
        }

        private string RunScenario()
        {
            GameManager gm = NewGame();
            gm.AddCleanCash(900);
            Assert.IsTrue(gm.TryBuyBusiness("ashford_spur", 0).success);
            Assert.IsTrue(gm.TryFormShell(Slice.Ashford, "corner_store").success);
            Assert.IsTrue(gm.TryBeginSitDown("nem_02").success);
            Assert.IsTrue(gm.TrySitDownMove(SitDownMoves.RevealLeverage).success);
            Assert.IsTrue(gm.TrySitDownMove(SitDownMoves.DemandTribute).success);
            gm.AdvanceTicks(1000);
            return StateSnapshot.Dump(gm.State);
        }
    }
}
