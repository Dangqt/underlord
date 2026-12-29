using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Underlord.Core;
using Underlord.Gameplay;
using Underlord.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// HARNESS STUB of the real recipe bench screen (Scripts/UI/RecipeBenchUI.cs is NOT compiled
    /// into HandsVerifier — it needs the full UnityEngine.UI / EventSystems surface). Same full
    /// type name + the public bool OpenForBench(LabBenchInteractable) method that
    /// LabBenchInteractable.Interact() invokes by reflection (UL.Gameplay cannot reference UL.UI).
    /// </summary>
    public sealed class RecipeBenchUI : UnityEngine.MonoBehaviour
    {
        public readonly List<Underlord.Gameplay.LabBenchInteractable> Opened = new List<Underlord.Gameplay.LabBenchInteractable>();
        public bool ReturnValue = true;

        public bool OpenForBench(Underlord.Gameplay.LabBenchInteractable bench)
        {
            Opened.Add(bench);
            return ReturnValue;
        }
    }
}

namespace Underlord.HandsVerifier
{
    /// <summary>
    /// Phase 2 UI (PM T-31) — Mixing / Recipe Bench: pure RecipeBenchFormat copy + view-models,
    /// engine-free RecipeBenchActions (real Core MixCalculator prediction / mutation chain /
    /// purity gate, validation, StartMix) against the REAL seeded catalog assets
    /// (Assets/_Project/Data/Core: 12 products / 44 ingredients / 28 effects / 31 mutation rules)
    /// and real Core, the RecipeBenchSession state machine, and the additive LabBenchInteractable
    /// screen hook (reflection) with legacy lab-upgrade fallback.
    /// </summary>
    public static partial class Tests
    {
        public static IEnumerable<KeyValuePair<string, Action>> RecipeBenchTests()
        {
            List<KeyValuePair<string, Action>> l = new List<KeyValuePair<string, Action>>();
            l.Add(T("RecipeBench_RealCatalog_Counts_And_Snapshot", RecipeBench_RealCatalog_Counts_And_Snapshot));
            l.Add(T("RecipeBench_Format_Copy_Strings_And_Clips", RecipeBench_Format_Copy_Strings_And_Clips));
            l.Add(T("RecipeBench_Keys_Glyphs_ShortLabels_IconCandidates", RecipeBench_Keys_Glyphs_ShortLabels_IconCandidates));
            l.Add(T("RecipeBench_Slots_Build_Empty_Unknown_And_PreviewLines", RecipeBench_Slots_Build_Empty_Unknown_And_PreviewLines));
            l.Add(T("RecipeBench_Predict_RealCore_Combos_Chain_Gate_MatchCore", RecipeBench_Predict_RealCore_Combos_Chain_Gate_MatchCore));
            l.Add(T("RecipeBench_Predict_Edge_TooMany_Unknown_NoEffect_Duplicates", RecipeBench_Predict_Edge_TooMany_Unknown_NoEffect_Duplicates));
            l.Add(T("RecipeBench_Session_State_Cycle_Remove_Name_Typing", RecipeBench_Session_State_Cycle_Remove_Name_Typing));
            l.Add(T("RecipeBench_RealCore_StartMix_Success_Stock_Feedback_Bottle", RecipeBench_RealCore_StartMix_Success_Stock_Feedback_Bottle));
            l.Add(T("RecipeBench_RealCore_StartMix_Named_Repeated_Duplicate_NoEffect", RecipeBench_RealCore_StartMix_Named_Repeated_Duplicate_NoEffect));
            l.Add(T("RecipeBench_RealCore_Refusals_Order_NoStock_HotbarFull_NoConsume", RecipeBench_RealCore_Refusals_Order_NoStock_HotbarFull_NoConsume));
            l.Add(T("RecipeBench_RealCore_Hotbar_SameKeyMerge_Fits_FullSlotRefused", RecipeBench_RealCore_Hotbar_SameKeyMerge_Fits_FullSlotRefused));
            l.Add(T("RecipeBench_NoGame_NullSafety_EveryEntryPoint", RecipeBench_NoGame_NullSafety_EveryEntryPoint));
            l.Add(T("RecipeBench_LabBenchHook_Reflection_Open_Decline_Flag_NoScreen", RecipeBench_LabBenchHook_Reflection_Open_Decline_Flag_NoScreen));
            l.Add(T("RecipeBench_Static_SourceGuards", RecipeBench_Static_SourceGuards));
            // --- order-sensitive mixing (Sal): pour-order note / price breakdown / tone / feedback
            l.Add(T("RecipeBench_Order_Format_Note_Price_Tone_And_Feedback", RecipeBench_Order_Format_Note_Price_Tone_And_Feedback));
            l.Add(T("RecipeBench_Order_Predict_And_StartMix_RealCore", RecipeBench_Order_Predict_And_StartMix_RealCore));
            return l;
        }

        // ------------------------------------------------------------------ fixtures

        private static Dictionary<string, string> RecipeBenchYaml(string path)
        {
            Dictionary<string, string> fields = new Dictionary<string, string>(StringComparer.Ordinal);
            string[] lines = File.ReadAllLines(path);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (!line.StartsWith("  ", StringComparison.Ordinal)) continue;
                int colon = line.IndexOf(':', 2);
                if (colon < 0) continue;
                string key = line.Substring(2, colon - 2).Trim();
                if (key.Length == 0 || key.StartsWith("m_", StringComparison.Ordinal)) continue;
                fields[key] = line.Substring(colon + 1).Trim();
            }
            return fields;
        }

        private static string YStr(Dictionary<string, string> f, string key)
        {
            string v;
            return f.TryGetValue(key, out v) ? (v ?? "") : "";
        }

        private static int YInt(Dictionary<string, string> f, string key)
        {
            int v;
            return f.TryGetValue(key, out var s) && int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : 0;
        }

        private static float YFloat(Dictionary<string, string> f, string key)
        {
            float v;
            return f.TryGetValue(key, out var s) && float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : 0f;
        }

        private static string[] RecipeBenchYamlFiles(string sub)
        {
            string root = Path.Combine(ScriptsDir, "..", "Data", "Core", sub);
            string[] files = Directory.GetFiles(root, "*.asset");
            Array.Sort(files, StringComparer.Ordinal);
            return files;
        }

        /// <summary>
        /// The real seeded catalog: 12 products, 44 ingredients, 28 effects and 31 mutation rules
        /// read from Assets/_Project/Data/Core/**/*.asset (YAML), on top of the minimal city /
        /// faction / site shell from NewCatalog() so GameManager.NewGame() runs.
        /// </summary>
        private static WorldCatalog RecipeBenchRealCatalog()
        {
            WorldCatalog c = NewCatalog();
            c.products.Clear();
            c.ingredients.Clear();
            c.effects.Clear();
            c.mutationRules.Clear();

            string[] productFiles = RecipeBenchYamlFiles("Products");
            for (int i = 0; i < productFiles.Length; i++)
            {
                Dictionary<string, string> f = RecipeBenchYaml(productFiles[i]);
                ProductData p = new ProductData();
                p.id = YStr(f, "id");
                p.displayName = YStr(f, "displayName");
                p.baseCost = YInt(f, "baseCost");
                p.baseValue = YInt(f, "baseValue");
                p.maxIngredients = YInt(f, "maxIngredients");
                p.harvestQuality = YInt(f, "harvestQuality") != 0;
                p.legendCapable = YInt(f, "legendCapable") != 0;
                p.scheme = (Underlord.Core.Minigames.MoneyScheme)YInt(f, "scheme");
                p.lineId = YStr(f, "lineId");
                c.products.Add(p);
            }
            string[] ingredientFiles = RecipeBenchYamlFiles("Ingredients");
            for (int i = 0; i < ingredientFiles.Length; i++)
            {
                Dictionary<string, string> f = RecipeBenchYaml(ingredientFiles[i]);
                IngredientData ing = new IngredientData();
                ing.id = YStr(f, "id");
                ing.displayName = YStr(f, "displayName");
                ing.cost = YInt(f, "cost");
                ing.valueAdd = YInt(f, "valueAdd");
                ing.potency = YInt(f, "potency");
                ing.effectId = YStr(f, "effectId");
                ing.reactionPartnerId = YStr(f, "reactionPartnerId");
                ing.reactionBonusValue = YInt(f, "reactionBonusValue");
                c.ingredients.Add(ing);
            }
            string[] effectFiles = RecipeBenchYamlFiles("Effects");
            for (int i = 0; i < effectFiles.Length; i++)
            {
                Dictionary<string, string> f = RecipeBenchYaml(effectFiles[i]);
                EffectData e = new EffectData();
                e.id = YStr(f, "id");
                e.displayName = YStr(f, "displayName");
                e.durationSec = YFloat(f, "durationSec");
                c.effects.Add(e);
            }
            string[] ruleFiles = RecipeBenchYamlFiles("MutationRules");
            for (int i = 0; i < ruleFiles.Length; i++)
            {
                Dictionary<string, string> f = RecipeBenchYaml(ruleFiles[i]);
                MutationRuleData r = new MutationRuleData();
                r.baseEffectId = YStr(f, "baseEffectId");
                r.ingredientId = YStr(f, "ingredientId");
                r.resultingEffectId = YStr(f, "resultingEffectId");
                r.crazeWeight = YFloat(f, "crazeWeight");
                c.mutationRules.Add(r);
            }
            // deterministic order (sorted by id) regardless of file system ordering
            c.products.Sort(delegate(ProductData a, ProductData b) { return string.CompareOrdinal(a.id, b.id); });
            c.ingredients.Sort(delegate(IngredientData a, IngredientData b) { return string.CompareOrdinal(a.id, b.id); });
            c.effects.Sort(delegate(EffectData a, EffectData b) { return string.CompareOrdinal(a.id, b.id); });
            return c;
        }

        private static GameManager RecipeBenchNewGame(out WorldCatalog catalog)
        {
            catalog = RecipeBenchRealCatalog();
            BalanceConfig cfg = NewConfig();
            GameManager gm = new GameManager(cfg, catalog);
            gm.NewGame();
            SetInstance(gm);
            return gm;
        }

        private static List<BottleStock> BenchBottles(GameManager gm)
        {
            return gm.State.player.bottles ?? new List<BottleStock>();
        }

        // ------------------------------------------------------------------ 1. real catalog + snapshot

        private static void RecipeBench_RealCatalog_Counts_And_Snapshot()
        {
            WorldCatalog catalog = RecipeBenchRealCatalog();
            Check.Equal(12, catalog.products.Count, "real catalog: 12 products");
            Check.Equal(44, catalog.ingredients.Count, "real catalog: 44 ingredients");
            Check.Equal(28, catalog.effects.Count, "real catalog: 28 effects");
            Check.Equal(31, catalog.mutationRules.Count, "real catalog: 31 mutation rules");

            RecipeBenchCatalog snap = RecipeBenchActions.Snapshot(catalog);
            Check.Equal(12, snap.products.Count, "snapshot products 12");
            Check.Equal(44, snap.ingredients.Count, "snapshot ingredients 44");
            Check.Equal(28, snap.effectDisplayNames.Count, "snapshot effect names 28");
            Check.Equal(12, snap.ProductIds().Count, "ProductIds 12");
            Check.Equal(44, snap.IngredientIds().Count, "IngredientIds 44");

            RecipeChoice elixir = snap.FindProduct("elixir");
            Check.True(elixir != null, "elixir product choice");
            Check.Equal("House Elixir", elixir.displayName, "elixir display name");
            Check.Equal("elixir", elixir.iconId, "elixir iconId = manifest id");
            Check.Equal("HOU", elixir.glyph, "elixir glyph HOU");
            Check.True(snap.FindProduct("herb") != null, "herb product");
            Check.Equal("Heartland Green", snap.FindProduct("herb").displayName, "herb display name");
            Check.Equal("legend", snap.FindProduct("legend_green").iconId, "legend_green icon alias -> legend");
            Check.Equal("legend_green", snap.FindProduct("legend_green").id, "legend_green id kept");

            RecipeChoice soda = snap.FindIngredient("soda");
            Check.Equal("Soda Pop", soda.displayName, "soda display name");
            Check.Equal("sugared", soda.effectId, "soda effect id");
            Check.Equal(35, soda.potency, "soda potency");
            Check.Equal("soda", soda.iconId, "soda iconId");
            Check.Equal("seed", snap.FindIngredient("seed_clone").iconId, "seed_clone icon alias -> seed");
            Check.Equal(0, snap.FindIngredient("seed_clone").potency, "seed_clone potency 0");
            Check.Equal("", snap.FindIngredient("seed_clone").effectId, "seed_clone effectless");

            Check.Equal("Anti-Gravity", snap.EffectLabel("anti_gravity"), "effect label Anti-Gravity");
            Check.Equal("Neon Glow", snap.EffectLabel("neon_glow"), "effect label Neon Glow");
            Check.Equal("heavy_lidded" == "x" ? "" : "Heavy-Lidded", snap.EffectLabel("heavy_lidded"), "effect label Heavy-Lidded");
            Check.Equal("unknown_effect", snap.EffectLabel("unknown_effect"), "unknown effect id returns the id");
            Check.Equal("", snap.EffectLabel(""), "empty effect id -> empty");
            Check.Equal("", snap.EffectLabel(null), "null effect id -> empty");

            // icon candidates: manifest is flat ui_icon_<id>; 3 aliases differ from the Core id
            string[] legendCandidates = RecipeBenchFormat.IconCandidates("legend_green");
            Check.Seq(new[] { "legend", "legend_green" }, legendCandidates, "legend_green candidates: alias then raw id");
            Check.Seq(new[] { "neon", "neon_glow" }, RecipeBenchFormat.IconCandidates("neon_glow"), "neon_glow candidates");
            Check.Seq(new[] { "seed", "seed_clone" }, RecipeBenchFormat.IconCandidates("seed_clone"), "seed_clone candidates");
            Check.Seq(new[] { "herb" }, RecipeBenchFormat.IconCandidates("herb"), "herb candidates");
            Check.Equal(0, RecipeBenchFormat.IconCandidates("").Length, "empty icon candidates");
            Check.Equal(0, RecipeBenchFormat.IconCandidates(null).Length, "null icon candidates");

            // null-safe snapshot
            RecipeBenchCatalog empty = RecipeBenchActions.Snapshot(null);
            Check.Equal(0, empty.products.Count, "null catalog snapshot empty");
            Check.Equal(0, empty.ingredients.Count, "null catalog snapshot empty ingredients");
            Check.Equal("flaming", empty.EffectLabel("flaming"), "empty snapshot effect label falls back to the id");
            Check.Equal("", empty.EffectLabel(""), "empty snapshot empty effect id -> empty");
        }

        // ------------------------------------------------------------------ 2. copy / strings / clips

        private static void RecipeBench_Format_Copy_Strings_And_Clips()
        {
            Check.Equal("MIXING BENCH", RecipeBenchFormat.ScreenTitle, "screen title");
            Check.Equal("RECIPE_BENCH_Panel", RecipeBenchFormat.PanelName, "panel name");
            Check.Equal(4, RecipeBenchFormat.SlotCount, "4 input slots");
            Check.Equal(3, RecipeBenchFormat.MaxMixIns, "3 mix-in slots");
            Check.Equal(8, RecipeBenchFormat.MaxPreviewLines, "8 preview rows max");
            Check.Equal(48, RecipeBenchFormat.RowMaxChars, "row max 48");
            Check.Equal(48, RecipeBenchFormat.FeedbackMaxChars, "feedback max 48");
            Check.Equal(24, RecipeBenchFormat.NameMaxChars, "name max 24");

            Check.Equal("INPUT SLOTS", RecipeBenchFormat.InputsHeading, "InputsHeading");
            Check.Equal("EFFECT PREVIEW", RecipeBenchFormat.PreviewHeading, "PreviewHeading");
            Check.Equal("MUTATION CHAIN", RecipeBenchFormat.ChainHeading, "ChainHeading");
            Check.Equal("STASH CHECK", RecipeBenchFormat.StockHeading, "StockHeading");
            Check.Equal("BATCH NAME", RecipeBenchFormat.NameHeading, "NameHeading");
            Check.Equal("Start Mix [Enter]", RecipeBenchFormat.StartLabel, "StartLabel");
            Check.Equal("\u25C0 [A]", RecipeBenchFormat.PrevLabel, "PrevLabel");
            Check.Equal("[D] \u25B6", RecipeBenchFormat.NextLabel, "NextLabel");
            Check.Equal("[X] Remove", RecipeBenchFormat.RemoveLabel, "RemoveLabel");

            Check.Equal("[W/S] slot \u00B7 [A/D] cycle \u00B7 [X] remove \u00B7 [N] name \u00B7 [Enter] Start Mix \u00B7 [Esc] close",
                RecipeBenchFormat.Hint, "hint exactly as specced");
            Check.True(RecipeBenchFormat.Hint.Length <= RecipeBenchFormat.HintMaxChars, "hint within HintMaxChars");
            Check.Equal("Type a batch name \u00B7 [Enter] save \u00B7 [Esc] cancel", RecipeBenchFormat.TypingHint, "typing hint");
            Check.True(RecipeBenchFormat.TypingHint.Length <= 48, "typing hint <= 48");

            Check.Equal("Pick a base product.", RecipeBenchFormat.PickBase, "PickBase copy");
            Check.Equal("Add at least 1 mix-in.", RecipeBenchFormat.AddMixIn, "AddMixIn copy");
            Check.Equal("No run active.", RecipeBenchFormat.NoRunActive, "NoRunActive copy");
            Check.Equal("Hotbar full \u2014 no room for the batch.", RecipeBenchFormat.HotbarFull, "HotbarFull copy");
            Check.Equal("Can't mix that recipe.", RecipeBenchFormat.InvalidRecipe, "InvalidRecipe copy");
            Check.Equal("Slot 0 is the base product.", RecipeBenchFormat.BaseStays, "BaseStays copy");
            Check.Equal("Nothing to remove.", RecipeBenchFormat.NothingToRemove, "NothingToRemove copy");
            Check.Equal("No mutation \u2014 single effect", RecipeBenchFormat.NoMutationLine, "NoMutationLine copy");
            Check.Equal("Pick base + mix-ins to preview effects.", RecipeBenchFormat.PreviewEmpty, "PreviewEmpty copy");
            Check.Equal("No effect from these mix-ins.", RecipeBenchFormat.NoEffectLine, "NoEffectLine copy");
            Check.Equal("Uses: nothing yet", RecipeBenchFormat.UsesNothing, "UsesNothing copy");
            Check.Equal("Batch name (optional) \u2014 e.g. 'Spur Special'", RecipeBenchFormat.BatchNameHint, "BatchNameHint copy");
            Check.Equal("Unnamed batch", RecipeBenchFormat.UnnamedBatch, "UnnamedBatch copy");
            Check.Equal("No Soda Pop in stock.", RecipeBenchFormat.NoStock("Soda Pop"), "NoStock copy");
            Check.Equal("Need 2 \u00D7 Soda Pop \u2014 1 in stock.", RecipeBenchFormat.ShortStock("Soda Pop", 2, 1), "ShortStock copy");
            Check.Equal("Too many mix-ins \u2014 max 2.", RecipeBenchFormat.TooManyMixIns(2), "TooManyMixIns copy");
            Check.Equal("Q110+ adds Anti-Gravity", RecipeBenchFormat.GateLine(110, "Anti-Gravity"), "GateLine copy");
            Check.Equal("", RecipeBenchFormat.GateLine(110, ""), "GateLine empty label -> empty");
            Check.Equal("Effect preview at Q100", RecipeBenchFormat.PreviewNote(100, false, 110), "PreviewNote no gate");
            Check.Equal("Effect preview at Q100 \u2014 step 2 needs Q110", RecipeBenchFormat.PreviewNote(100, true, 110), "PreviewNote with gate");
            Check.Equal("Effect preview at Q100", RecipeBenchFormat.PreviewNote(100, true, 100), "gate percent not above quality -> plain note");
            Check.Equal("Base product \u2014 House Elixir",
                RecipeBenchFormat.Subtitle(RecipeBenchActions.Snapshot(RecipeBenchRealCatalog()), "elixir"), "subtitle with base");
            Check.Equal("Pick a base product.", RecipeBenchFormat.Subtitle(null, "elixir"), "subtitle without catalog");

            // batch names
            Check.Equal("Batch: Spur Special", RecipeBenchFormat.BatchLine("Spur Special"), "BatchLine named");
            Check.Equal("Unnamed batch", RecipeBenchFormat.BatchLine("   "), "BatchLine blank -> unnamed");
            Check.Equal("Spur Special", RecipeBenchFormat.CleanBatchName("Spur\nSpecial"), "CleanBatchName newline -> space");
            Check.Equal("Spur Special", RecipeBenchFormat.CleanBatchName("Spur   Special"), "CleanBatchName collapses spaces");
            Check.Equal("Spur Special", RecipeBenchFormat.SanitizeBatchName("  Spur Special  "), "SanitizeBatchName trims");
            Check.Equal(24, RecipeBenchFormat.SanitizeBatchName(new string('a', 40)).Length, "name clipped to 24");
            Check.Equal("", RecipeBenchFormat.SanitizeBatchName(null), "null name -> empty");

            // feedback copy
            Check.Equal("Mixed 1 \u00D7 House Elixir \u2014 Flaming \u2192 Wired (Q100).",
                RecipeBenchFormat.MixedFeedback("House Elixir", "", "Flaming \u2192 Wired", 100), "MixedFeedback unnamed");
            Check.Equal("Mixed 'Spur Special' \u2014 Flaming \u2192 Wired (Q100).",
                RecipeBenchFormat.MixedFeedback("House Elixir", "Spur Special", "Flaming \u2192 Wired", 100), "MixedFeedback with batch name");
            Check.Equal("Mixed 1 \u00D7 House Elixir \u2014 no effect (Q100).",
                RecipeBenchFormat.MixedFeedback("House Elixir", "", "", 100), "MixedFeedback no effect");
            Check.Equal("Mixed 1 \u00D7 Small-batch bourbon \u2014 Sugared (Q100).",
                RecipeBenchFormat.MixedFeedback("Small-batch bourbon", "", "Sugared", 100), "MixedFeedback long product 47 chars");
            string longFb = RecipeBenchFormat.MixedFeedback("Small-batch bourbon", "", "Flaming \u2192 Wired", 100);
            Check.True(longFb.Length <= 48, "MixedFeedback clipped to 48");
            Check.True(longFb.EndsWith("\u2026"), "MixedFeedback clipped with ellipsis");

            // every fixed copy string is within its budget
            string[] rows =
            {
                RecipeBenchFormat.PickBase, RecipeBenchFormat.AddMixIn, RecipeBenchFormat.NoRunActive,
                RecipeBenchFormat.HotbarFull, RecipeBenchFormat.InvalidRecipe, RecipeBenchFormat.BaseStays,
                RecipeBenchFormat.NothingToRemove, RecipeBenchFormat.NoMutationLine, RecipeBenchFormat.PreviewEmpty,
                RecipeBenchFormat.NoEffectLine, RecipeBenchFormat.UsesNothing, RecipeBenchFormat.BatchNameHint,
                RecipeBenchFormat.UnnamedBatch, RecipeBenchFormat.BaseRoleLabel, RecipeBenchFormat.EmptyBaseLabel,
                RecipeBenchFormat.EmptyMixInLabel, RecipeBenchFormat.PreviewNote(100, true, 110),
                RecipeBenchFormat.GateLine(110, "Anti-Gravity"), RecipeBenchFormat.StockLine(2, 2),
                RecipeBenchFormat.Subtitle(null, ""), RecipeBenchFormat.NoStock("Soda Pop"),
                RecipeBenchFormat.ShortStock("Soda Pop", 2, 1), RecipeBenchFormat.TooManyMixIns(2)
            };
            for (int i = 0; i < rows.Length; i++)
            {
                Check.True(rows[i].Length > 0 && rows[i].Length <= 48, "row copy <= 48 chars: " + rows[i] + " (" + rows[i].Length + ")");
            }

            Check.Equal(48, RecipeBenchFormat.ClipFeedback(new string('x', 100)).Length, "ClipFeedback 48");
            Check.True(RecipeBenchFormat.ClipFeedback(new string('x', 100)).EndsWith("\u2026"), "ClipFeedback ellipsis");
            Check.Equal("", RecipeBenchFormat.ClipFeedback(null), "ClipFeedback null");
            Check.Equal("abc", RecipeBenchFormat.Clip("abc", 10), "Clip keeps short");
            Check.Equal("ab\u2026", RecipeBenchFormat.Clip("abcd", 3), "Clip 3 -> 2 + ellipsis");
            Check.Equal("abcdef\u2026", RecipeBenchFormat.Clip("abcdefghi", 7), "Clip 7 -> 6 + ellipsis");
            Check.Equal("", RecipeBenchFormat.Clip("abc", 0), "Clip 0 -> empty");
        }

        // ------------------------------------------------------------------ 3. keys / glyphs

        private static void RecipeBench_Keys_Glyphs_ShortLabels_IconCandidates()
        {
            Check.Equal(RecipeBenchKey.Up, RecipeBenchFormat.KeyAction("W", false), "W -> Up");
            Check.Equal(RecipeBenchKey.Up, RecipeBenchFormat.KeyAction("UpArrow", false), "UpArrow -> Up");
            Check.Equal(RecipeBenchKey.Down, RecipeBenchFormat.KeyAction("S", false), "S -> Down");
            Check.Equal(RecipeBenchKey.Down, RecipeBenchFormat.KeyAction("DownArrow", false), "DownArrow -> Down");
            Check.Equal(RecipeBenchKey.Left, RecipeBenchFormat.KeyAction("A", false), "A -> Left");
            Check.Equal(RecipeBenchKey.Left, RecipeBenchFormat.KeyAction("LeftArrow", false), "LeftArrow -> Left");
            Check.Equal(RecipeBenchKey.Right, RecipeBenchFormat.KeyAction("D", false), "D -> Right");
            Check.Equal(RecipeBenchKey.Right, RecipeBenchFormat.KeyAction("RightArrow", false), "RightArrow -> Right");
            Check.Equal(RecipeBenchKey.Remove, RecipeBenchFormat.KeyAction("X", false), "X -> Remove");
            Check.Equal(RecipeBenchKey.Remove, RecipeBenchFormat.KeyAction("Delete", false), "Delete -> Remove");
            Check.Equal(RecipeBenchKey.Remove, RecipeBenchFormat.KeyAction("Backspace", false), "Backspace -> Remove (typing mode handles real backspace)");
            Check.Equal(RecipeBenchKey.Name, RecipeBenchFormat.KeyAction("N", false), "N -> Name");
            Check.Equal(RecipeBenchKey.Start, RecipeBenchFormat.KeyAction("Return", false), "Return -> Start");
            Check.Equal(RecipeBenchKey.Start, RecipeBenchFormat.KeyAction("KeypadEnter", true), "KeypadEnter -> Start");
            Check.Equal(RecipeBenchKey.Close, RecipeBenchFormat.KeyAction("Escape", false), "Escape -> Close");
            Check.Equal(RecipeBenchKey.Close, RecipeBenchFormat.KeyAction("esc", false), "esc -> Close");
            Check.Equal(RecipeBenchKey.None, RecipeBenchFormat.KeyAction("Z", false), "Z -> None");
            Check.Equal(RecipeBenchKey.None, RecipeBenchFormat.KeyAction("", false), "empty -> None");
            Check.Equal(RecipeBenchKey.None, RecipeBenchFormat.KeyAction(null, false), "null -> None");
            Check.Equal(RecipeBenchKey.None, RecipeBenchFormat.KeyAction("Space", false), "Space -> None");
            Check.Equal(RecipeBenchKey.Start, RecipeBenchFormat.KeyAction(" return ", false), "trimmed lowercase return");

            Check.Equal("BASE PRODUCT", RecipeBenchFormat.RoleLabel(0), "role 0");
            Check.Equal("MIX-IN 1", RecipeBenchFormat.RoleLabel(1), "role 1");
            Check.Equal("MIX-IN 2", RecipeBenchFormat.RoleLabel(2), "role 2");
            Check.Equal("MIX-IN 3", RecipeBenchFormat.RoleLabel(3), "role 3");
            Check.Equal("", RecipeBenchFormat.RoleLabel(-1), "role -1 empty");
            Check.Equal("", RecipeBenchFormat.RoleLabel(4), "role 4 empty");

            Check.Equal("HOU", RecipeBenchFormat.Glyph("House Elixir", "elixir"), "glyph from display name (first 3 letters)");
            Check.Equal("SOD", RecipeBenchFormat.Glyph("Soda Pop", "soda"), "glyph Soda Pop");
            Check.Equal("AB", RecipeBenchFormat.Glyph("A b", "x"), "glyph skips spaces, short");
            Check.Equal("HER", RecipeBenchFormat.Glyph("herb", "herb"), "glyph uppercases");
            Check.Equal("X9", RecipeBenchFormat.Glyph("", "x9"), "glyph falls back to id");
            Check.Equal("?", RecipeBenchFormat.Glyph("", ""), "glyph none -> ?");
            Check.Equal("?", RecipeBenchFormat.Glyph(null, null), "glyph null -> ?");

            Check.Equal("House Eli\u2026", RecipeBenchFormat.ShortLabel("House Elixir"), "ShortLabel clipped to 10");
            Check.Equal("Herb", RecipeBenchFormat.ShortLabel("  Herb "), "ShortLabel trims");
            Check.Equal("", RecipeBenchFormat.ShortLabel(null), "ShortLabel null");
            Check.Equal("", RecipeBenchFormat.ShortLabel("   "), "ShortLabel blank");
            Check.True(RecipeBenchFormat.ShortLabel("Small-batch bourbon").Length <= RecipeBenchFormat.ShortLabelMaxChars, "ShortLabel max 10");
        }

        // ------------------------------------------------------------------ 4. slots + preview lines

        private static void RecipeBench_Slots_Build_Empty_Unknown_And_PreviewLines()
        {
            WorldCatalog catalog = RecipeBenchRealCatalog();
            RecipeBenchCatalog snap = RecipeBenchActions.Snapshot(catalog);

            List<RecipeSlotView> views = RecipeBenchFormat.BuildSlots(snap, "elixir", new List<string> { "soda", "", "" });
            Check.Equal(4, views.Count, "4 slot views");
            RecipeSlotView baseView = views[0];
            Check.True(baseView.isBase, "slot 0 is base");
            Check.False(baseView.empty, "base filled");
            Check.Equal("BASE PRODUCT", baseView.roleLabel, "slot 0 role");
            Check.Equal("elixir", baseView.itemId, "slot 0 itemId");
            Check.Equal("", baseView.ingredientId, "slot 0 ingredientId empty");
            Check.Equal("elixir", baseView.iconId, "slot 0 iconId");
            Check.Equal("HOU", baseView.glyph, "slot 0 glyph");
            Check.Equal("House Elixir", baseView.label, "slot 0 label");
            Check.Equal("House Eli\u2026", baseView.shortLabel, "slot 0 shortLabel");

            RecipeSlotView mix1 = views[1];
            Check.False(mix1.isBase, "slot 1 mix-in");
            Check.False(mix1.empty, "slot 1 filled");
            Check.Equal("MIX-IN 1", mix1.roleLabel, "slot 1 role");
            Check.Equal("soda", mix1.itemId, "slot 1 itemId");
            Check.Equal("soda", mix1.ingredientId, "slot 1 ingredientId");
            Check.Equal("Soda Pop", mix1.label, "slot 1 label");
            Check.Equal("SOP" == "x" ? "" : "SOD", mix1.glyph, "slot 1 glyph from display name");
            Check.Equal("Soda Pop", mix1.shortLabel, "slot 1 shortLabel");

            RecipeSlotView mix2 = views[2];
            Check.True(mix2.empty, "slot 2 empty");
            Check.Equal("MIX-IN 2", mix2.roleLabel, "slot 2 role");
            Check.Equal("+ Add mix-in", mix2.label, "slot 2 empty label");
            Check.Equal("+", mix2.glyph, "slot 2 glyph +");
            Check.Equal("+", mix2.shortLabel, "slot 2 shortLabel +");
            Check.Equal("", mix2.iconId, "slot 2 iconId empty");
            Check.Equal("", mix2.ingredientId, "slot 2 ingredientId empty");
            Check.Equal("+ Add mix-in", views[3].label, "slot 3 empty label");
            Check.Equal(3, views[3].index, "slot 3 index");

            // empty base + null list
            List<RecipeSlotView> emptyViews = RecipeBenchFormat.BuildSlots(snap, "", null);
            Check.Equal(4, emptyViews.Count, "empty views 4");
            Check.True(emptyViews[0].empty, "empty base");
            Check.Equal("Pick a base product", emptyViews[0].label, "empty base label");
            Check.Equal("BASE", emptyViews[0].shortLabel, "empty base shortLabel BASE");
            Check.Equal("+", emptyViews[0].glyph, "empty base glyph +");
            Check.Equal("MIX-IN 1", emptyViews[1].roleLabel, "empty mix-in 1 role");

            // unknown ids render as empty cells but keep the raw id for diagnostics
            List<RecipeSlotView> unknown = RecipeBenchFormat.BuildSlots(snap, "nope_product", new List<string> { "nope_ing" });
            Check.True(unknown[0].empty, "unknown product -> empty cell");
            Check.Equal("nope_product", unknown[0].itemId, "unknown product id kept");
            Check.True(unknown[1].empty, "unknown ingredient -> empty cell");
            Check.Equal("nope_ing", unknown[1].ingredientId, "unknown ingredient id kept");
            Check.Equal(4, RecipeBenchFormat.BuildSlots(null, "elixir", new List<string> { "soda" }).Count, "null catalog still builds 4 empty cells");
            Check.True(RecipeBenchFormat.BuildSlots(null, "elixir", null)[0].empty, "null catalog -> empty base");
            Check.Equal("MIX-IN 3", RecipeBenchFormat.BuildSlots(snap, "", new List<string> { "a", "b", "c" })[3].roleLabel, "extra ids beyond list tolerated");

            // preview lines
            List<string> ids = RecipeBenchFormat.PreviewEffectIds("flaming", new List<string> { "wired" });
            Check.Seq(new[] { "flaming", "wired" }, ids, "PreviewEffectIds dominant + chain");
            Check.Seq(new[] { "flaming" }, RecipeBenchFormat.PreviewEffectIds("flaming", null), "PreviewEffectIds no chain");
            Check.Equal(0, RecipeBenchFormat.PreviewEffectIds("", new List<string> { "", null }).Count, "PreviewEffectIds skips empty");

            List<RecipePreviewLine> lines = RecipeBenchFormat.PreviewLines(snap, new List<string> { "flaming", "wired" });
            Check.Equal(2, lines.Count, "2 preview lines");
            Check.Equal(0, lines[0].index, "line 0 index");
            Check.Equal("flaming", lines[0].effectId, "line 0 effectId");
            Check.Equal("flaming", lines[0].iconId, "line 0 iconId");
            Check.Equal("Flaming", lines[0].label, "line 0 label");
            Check.Equal("FLA", lines[0].glyph, "line 0 glyph");
            Check.Equal(RecipeBenchFormat.ToneDominant, lines[0].tone, "line 0 tone dominant");
            Check.Equal(1, lines[1].index, "line 1 index");
            Check.Equal("wired", lines[1].effectId, "line 1 effectId");
            Check.Equal("Wired", lines[1].label, "line 1 label");
            Check.Equal(RecipeBenchFormat.ToneMutation, lines[1].tone, "line 1 tone mutation");

            // consecutive duplicates collapse; empties skipped; max 8 rows
            List<RecipePreviewLine> deduped = RecipeBenchFormat.PreviewLines(snap, new List<string> { "flaming", "flaming", "", null, "wired", "wired" });
            Check.Equal(2, deduped.Count, "consecutive duplicates collapse");
            List<string> many = new List<string>();
            for (int i = 0; i < 12; i++) many.Add("fx" + i);
            Check.Equal(RecipeBenchFormat.MaxPreviewLines, RecipeBenchFormat.PreviewLines(snap, many).Count, "preview capped at 8 lines");
            Check.Equal(0, RecipeBenchFormat.PreviewLines(snap, null).Count, "null effect ids -> no lines");
            Check.Equal("fx0", RecipeBenchFormat.PreviewLines(snap, new List<string> { "fx0" })[0].label, "unknown effect label falls back to id");
        }

        // ------------------------------------------------------------------ 5. prediction vs real Core

        private static void RecipeBench_Predict_RealCore_Combos_Chain_Gate_MatchCore()
        {
            WorldCatalog catalog = RecipeBenchRealCatalog();
            BalanceConfig cfg = NewConfig();
            RecipeBenchCatalog snap = RecipeBenchActions.Snapshot(catalog);

            // --- combo 1: House Elixir + Chili Honey + Ghost Pepper -> Flaming + Flaming/GhostPepper -> Wired
            List<string> ids1 = new List<string> { "chili_honey", "ghost_pepper" };
            RecipeBenchPrediction p1 = RecipeBenchActions.Predict(catalog, cfg, "elixir", ids1);
            Check.True(p1.valid, "elixir + chili_honey + ghost_pepper valid: " + p1.error);
            Check.Equal("House Elixir", p1.baseProductName, "p1 base name");
            Check.Equal(2, p1.maxMixIns, "elixir max mix-ins 2 (min(config 4, product 2))");
            Check.Equal(2, p1.ingredientCount, "p1 ingredient count");
            Check.Equal("flaming", p1.dominantEffectId, "p1 dominant flaming (chili_honey 55 > ghost_pepper 50)");
            Check.Equal("Flaming", p1.dominantEffectLabel, "p1 dominant label");
            Check.Seq(new[] { "wired" }, p1.chainEffectIds, "p1 chain [wired]");
            Check.Seq(new[] { "Wired" }, p1.chainEffectLabels, "p1 chain labels");
            Check.Equal("wired", p1.resolvedEffectId, "p1 resolved wired");
            Check.Equal("Wired", p1.resolvedEffectLabel, "p1 resolved label");
            Check.Equal(100, p1.qualityPercent, "p1 quality Q100");
            Check.False(p1.HasGate, "p1 no purity-gate step");
            Check.Equal(62, p1.price, "p1 price (52 + 5 + 5) at Q100 day");

            // equality with Core itself
            MixResult core1 = MixCalculator.Evaluate(new MixedBatch("elixir", ids1, cfg.shakeQualityStandard), cfg, catalog, 1f);
            Check.True(core1.valid, "core1 valid");
            Check.Equal(core1.dominantEffectId, p1.dominantEffectId, "p1 dominant == Core");
            Check.Equal(core1.resolvedEffectId, p1.resolvedEffectId, "p1 resolved == Core");
            Check.Equal(core1.mutationChain.Count, p1.chainEffectIds.Count, "p1 chain count == Core");
            for (int i = 0; i < core1.mutationChain.Count; i++) Check.Equal(core1.mutationChain[i], p1.chainEffectIds[i], "p1 chain[i] == Core");
            Check.Equal(core1.price, p1.price, "p1 price == Core");

            Check.Seq(new[] { "flaming", "wired" }, p1.PreviewEffectIds(), "p1 preview effect ids");
            List<RecipePreviewLine> lines1 = RecipeBenchFormat.PreviewLines(snap, p1.PreviewEffectIds());
            Check.Equal(2, lines1.Count, "p1 preview lines 2");
            Check.Equal("Flaming", lines1[0].label, "p1 preview line 0 Flaming");
            Check.Equal("Wired", lines1[1].label, "p1 preview line 1 Wired");
            Check.Equal("Mutation chain: Flaming \u2192 Wired", RecipeBenchFormat.MutationsLine(snap, p1.dominantEffectId, p1.chainEffectIds), "p1 chain line");
            Check.Equal("Flaming \u2192 Wired", RecipeBenchFormat.EffectSummary(snap, p1.dominantEffectId, p1.chainEffectIds), "p1 effect summary");
            Check.Equal("Effect preview at Q100", RecipeBenchFormat.PreviewNote(p1.qualityPercent, p1.HasGate, p1.gatePercent), "p1 preview note");

            // --- combo 2: no mutation (Elixir + Soda -> Sugared only)
            List<string> ids2 = new List<string> { "soda" };
            RecipeBenchPrediction p2 = RecipeBenchActions.Predict(catalog, cfg, "elixir", ids2);
            Check.True(p2.valid, "p2 valid");
            Check.Equal("sugared", p2.dominantEffectId, "p2 dominant sugared");
            Check.Equal("Sugared", p2.dominantEffectLabel, "p2 dominant label");
            Check.False(p2.HasChain, "p2 no chain");
            Check.Equal("sugared", p2.resolvedEffectId, "p2 resolved sugared");
            Check.False(p2.HasGate, "p2 no gate");
            Check.Equal(54, p2.price, "p2 price 52 + 2");
            Check.Equal("No mutation \u2014 single effect", RecipeBenchFormat.MutationsLine(snap, p2.dominantEffectId, p2.chainEffectIds), "p2 no-mutation line");
            Check.Equal(1, RecipeBenchFormat.PreviewLines(snap, p2.PreviewEffectIds()).Count, "p2 one preview line");

            // --- combo 3: purity-gated depth-2 chain at Q100 (Bourbon + Blue Lotus + Flu Medicine + Soda)
            // dreamy + flu_medicine -> shrinking (step 1); shrinking + soda -> anti_gravity needs quality >= 1.10
            List<string> ids3 = new List<string> { "blue_lotus", "flu_medicine", "soda" };
            RecipeBenchPrediction p3 = RecipeBenchActions.Predict(catalog, cfg, "bourbon", ids3);
            Check.True(p3.valid, "p3 valid: " + p3.error);
            Check.Equal(3, p3.maxMixIns, "bourbon max mix-ins 3 (min(config 4, product 3))");
            Check.Equal("dreamy", p3.dominantEffectId, "p3 dominant dreamy (blue_lotus 45 > flu_medicine 42 > soda 35)");
            Check.Seq(new[] { "shrinking" }, p3.chainEffectIds, "p3 Q100 chain stops at [shrinking]");
            Check.Equal("shrinking", p3.resolvedEffectId, "p3 resolved shrinking");
            Check.True(p3.HasGate, "p3 has purity-gate step");
            Check.Equal("anti_gravity", p3.gateEffectId, "p3 gate effect anti_gravity");
            Check.Equal("Anti-Gravity", p3.gateEffectLabel, "p3 gate label");
            Check.Equal(110, p3.gatePercent, "p3 gate percent 110");
            Check.Equal(100, p3.qualityPercent, "p3 quality Q100");
            Check.Equal("Mutation chain: Dreamy \u2192 Shrinking", RecipeBenchFormat.MutationsLine(snap, p3.dominantEffectId, p3.chainEffectIds), "p3 Q100 chain line");
            Check.Equal("Effect preview at Q100 \u2014 step 2 needs Q110", RecipeBenchFormat.PreviewNote(p3.qualityPercent, p3.HasGate, p3.gatePercent), "p3 note");
            Check.Equal("Q110+ adds Anti-Gravity", RecipeBenchFormat.GateLine(p3.gatePercent, p3.gateEffectLabel), "p3 gate line");
            // Core at high quality (1.2) reaches the second step
            MixResult core3High = MixCalculator.Evaluate(new MixedBatch("bourbon", ids3, cfg.shakeQualityHigh), cfg, catalog, 1f);
            Check.True(core3High.valid, "core3 high valid");
            Check.Equal(2, core3High.mutationChain.Count, "Core Q120 chain depth 2");
            Check.Equal(p3.gateEffectId, core3High.mutationChain[1], "gate effect == Core Q120 step 2");
            Check.Equal("dreamy", core3High.dominantEffectId, "p3 dominant == Core Q120 dominant");
            // at Q100 Core agrees with the preview
            MixResult core3Std = MixCalculator.Evaluate(new MixedBatch("bourbon", ids3, cfg.shakeQualityStandard), cfg, catalog, 1f);
            Check.Equal(core3Std.dominantEffectId, p3.dominantEffectId, "p3 dominant == Core Q100");
            Check.Equal(core3Std.mutationChain.Count, p3.chainEffectIds.Count, "p3 Q100 chain == Core Q100");
            Check.Equal(core3Std.mutationChain[0], p3.chainEffectIds[0], "p3 Q100 chain[0] == Core");

            // --- combo 4: second gated chain (Bourbon + Pickle Juice + Soda + Donuts -> hoppy -> anti_gravity -> explosive)
            List<string> ids4 = new List<string> { "pickle_juice", "soda", "donuts" };
            RecipeBenchPrediction p4 = RecipeBenchActions.Predict(catalog, cfg, "bourbon", ids4);
            Check.True(p4.valid, "p4 valid");
            Check.Equal("hoppy", p4.dominantEffectId, "p4 dominant hoppy");
            Check.Seq(new[] { "anti_gravity" }, p4.chainEffectIds, "p4 Q100 chain [anti_gravity]");
            Check.Equal("explosive", p4.gateEffectId, "p4 gate effect = explosive (anti_gravity + donuts)");
            Check.Equal("Explosive", p4.gateEffectLabel, "p4 gate label Explosive");
            MixResult core4High = MixCalculator.Evaluate(new MixedBatch("bourbon", ids4, cfg.shakeQualityHigh), cfg, catalog, 1f);
            Check.Equal(2, core4High.mutationChain.Count, "Core Q120 chain depth 2 for combo 4");
            Check.Equal(p4.gateEffectId, core4High.mutationChain[1], "p4 gate effect == Core Q120 step 2");

            // --- max mix-ins per product: legend_green allows 4 (slot limit stays 3), herb 2
            Check.Equal(4, RecipeBenchActions.Predict(catalog, cfg, "legend_green", null).maxMixIns, "legend_green allows 4 mix-ins (Core cap)");
            Check.Equal(2, RecipeBenchActions.Predict(catalog, cfg, "herb", null).maxMixIns, "herb allows 2 mix-ins");

            // --- UsesLine / StockLine from the same snapshot
            Check.Equal("Uses 1 \u00D7 Chili Honey \u00B7 1 \u00D7 Ghost Pepper", RecipeBenchFormat.UsesLine(snap, ids1), "UsesLine combo 1");
            Check.Equal("Uses 1 \u00D7 Soda Pop \u00B7 1 \u00D7 Chili Honey", RecipeBenchFormat.UsesLine(snap, new List<string> { "soda", "chili_honey" }), "UsesLine example");
            Check.Equal("Uses 2 \u00D7 Soda Pop", RecipeBenchFormat.UsesLine(snap, new List<string> { "soda", "soda" }), "UsesLine duplicates");
            Check.Equal("Uses: nothing yet", RecipeBenchFormat.UsesLine(snap, new List<string>()), "UsesLine empty list");
            Check.Equal("Uses: nothing yet", RecipeBenchFormat.UsesLine(snap, null), "UsesLine null");
            Check.Equal("Ingredients in stock: 2 / 2", RecipeBenchFormat.StockLine(2, 2), "StockLine 2/2");
            Check.Equal("Ingredients in stock: 3 / 2", RecipeBenchFormat.StockLine(3, 2), "StockLine excess");
            Check.Equal("Ingredients in stock: 0 / 0", RecipeBenchFormat.StockLine(-4, -1), "StockLine clamps zeros");
            Check.True(RecipeBenchFormat.UsesLine(snap, new List<string> { "amber_drop", "bloom_tonic", "copper_sulfate" }).Length <= 48, "UsesLine clipped to 48");
        }

        // ------------------------------------------------------------------ 6. prediction edge cases

        private static void RecipeBench_Predict_Edge_TooMany_Unknown_NoEffect_Duplicates()
        {
            WorldCatalog catalog = RecipeBenchRealCatalog();
            BalanceConfig cfg = NewConfig();
            RecipeBenchCatalog snap = RecipeBenchActions.Snapshot(catalog);

            // too many mix-ins for the product (herb max 2) -> Core error + friendly refusal
            RecipeBenchPrediction tooMany = RecipeBenchActions.Predict(catalog, cfg, "herb", new List<string> { "soda", "chili_honey", "mint_shiver" });
            Check.False(tooMany.valid, "herb + 3 mix-ins invalid");
            Check.True(tooMany.error.StartsWith("too many ingredients: 3 > 2", StringComparison.Ordinal), "Core error too many ingredients: " + tooMany.error);
            Check.Equal(2, tooMany.maxMixIns, "maxMixIns 2 reported");
            Check.Equal("Too many mix-ins \u2014 max 2.", RecipeBenchActions.Validate(GameManagerForBench(catalog, out _), "herb", new List<string> { "soda", "chili_honey", "mint_shiver" }, snap, tooMany), "friendly too-many refusal");

            // unknown ingredient -> Core error clipped to 48
            RecipeBenchPrediction unknown = RecipeBenchActions.Predict(catalog, cfg, "elixir", new List<string> { "nope" });
            Check.False(unknown.valid, "unknown ingredient invalid");
            Check.True(unknown.error.StartsWith("unknown ingredient at index 0", StringComparison.Ordinal), "Core unknown ingredient error");
            string unknownRefusal = RecipeBenchActions.Validate(GameManagerForBench(catalog, out _), "elixir", new List<string> { "nope" }, snap, unknown);
            Check.True(unknownRefusal.Length <= 48 && unknownRefusal.IndexOf("unknown ingredient", StringComparison.Ordinal) == 0, "unknown ingredient refusal clipped: " + unknownRefusal);

            // no-effect mix-in (seed_clone potency 0, no effect)
            RecipeBenchPrediction noEffect = RecipeBenchActions.Predict(catalog, cfg, "elixir", new List<string> { "seed_clone" });
            Check.True(noEffect.valid, "elixir + seed_clone valid recipe");
            Check.Equal("", noEffect.dominantEffectId, "no dominant effect");
            Check.Equal("", noEffect.dominantEffectLabel, "no dominant label");
            Check.Equal(0, noEffect.chainEffectIds.Count, "no chain");
            Check.Equal("", noEffect.resolvedEffectId, "no resolved effect");
            Check.Equal(0, noEffect.PreviewEffectIds().Count, "no preview effect ids");
            Check.Equal(0, RecipeBenchFormat.PreviewLines(snap, noEffect.PreviewEffectIds()).Count, "no preview lines");
            Check.Equal("", RecipeBenchFormat.EffectSummary(snap, noEffect.dominantEffectId, noEffect.chainEffectIds), "no effect summary");
            Check.Equal("No mutation \u2014 single effect", RecipeBenchFormat.MutationsLine(snap, noEffect.dominantEffectId, noEffect.chainEffectIds), "no-effect chain line");

            // duplicate mix-ins
            RecipeBenchPrediction dup = RecipeBenchActions.Predict(catalog, cfg, "elixir", new List<string> { "soda", "soda" });
            Check.True(dup.valid, "duplicate mix-ins valid");
            Check.Equal(2, dup.ingredientCount, "duplicate counted twice");
            Check.Seq(new[] { "soda", "soda" }, dup.ingredientIds, "duplicate ids kept in order");
            Check.Equal("sugared", dup.dominantEffectId, "duplicate dominant sugared");
            Check.Equal(0, dup.chainEffectIds.Count, "duplicate no chain");
            Check.Equal("Uses 2 \u00D7 Soda Pop", RecipeBenchFormat.UsesLine(snap, new List<string> { "soda", "soda" }), "duplicate uses line");
            List<int> counts = new List<int>();
            Check.Seq(new[] { "soda" }, RecipeBenchActions.NeedIds(new List<string> { "soda", "soda", "" }, counts), "NeedIds dedupes");
            Check.Seq(new[] { 2 }, counts, "NeedIds counts duplicates");
            Check.Equal(2, RecipeBenchActions.TotalNeed(new List<string> { "soda", "soda" }), "TotalNeed 2");
            Check.Equal(0, RecipeBenchActions.TotalNeed(null), "TotalNeed null 0");

            // empty base / base unknown / no config / no catalog -> invalid with empty error (Validate gives Pick a base product.)
            RecipeBenchPrediction emptyBase = RecipeBenchActions.Predict(catalog, cfg, "", new List<string> { "soda" });
            Check.False(emptyBase.valid, "empty base invalid");
            Check.Equal("", emptyBase.error, "empty base error empty");
            RecipeBenchPrediction unknownBase = RecipeBenchActions.Predict(catalog, cfg, "nope_product", new List<string> { "soda" });
            Check.False(unknownBase.valid, "unknown base invalid");
            Check.Equal("", unknownBase.error, "unknown base error empty");
            Check.False(RecipeBenchActions.Predict(null, null, "elixir", new List<string> { "soda" }).valid, "null catalog/cfg invalid");
            Check.False(RecipeBenchActions.Predict(catalog, cfg, "elixir", null).valid == false && RecipeBenchActions.Predict(catalog, cfg, "elixir", null).dominantEffectId == "",
                "empty recipe: valid but no effect");
            Check.True(RecipeBenchActions.Predict(catalog, cfg, "elixir", null).maxMixIns == 2, "maxMixIns still reported with no mix-ins");

            // config cap tighter than the product cap: maxIngredientsPerBottle 1 -> maxMixIns 1
            BalanceConfig one = NewConfig();
            one.maxIngredientsPerBottle = 1;
            Check.Equal(1, RecipeBenchActions.Predict(catalog, one, "bourbon", null).maxMixIns, "config cap wins (1)");
            // purity gate disabled in config (min purity above high quality) -> no gate note
            BalanceConfig noGate = NewConfig();
            noGate.mutationChainMinPurity = 1.5f;
            RecipeBenchPrediction gatedOff = RecipeBenchActions.Predict(catalog, noGate, "bourbon", new List<string> { "blue_lotus", "flu_medicine", "soda" });
            Check.False(gatedOff.HasGate, "no gate step when mutationChainMinPurity > shakeQualityHigh");
            Check.False(RecipeBenchActions.Predict(catalog, noGate, "elixir", new List<string> { "soda" }).HasGate, "no gate when no chain");
        }

        private static GameManager GameManagerForBench(WorldCatalog catalog, out WorldCatalog used)
        {
            used = catalog;
            GameManager gm = new GameManager(NewConfig(), catalog);
            gm.NewGame();
            SetInstance(gm);
            return gm;
        }

        // ------------------------------------------------------------------ 7. session state machine

        private static void RecipeBench_Session_State_Cycle_Remove_Name_Typing()
        {
            RecipeBenchCatalog snap = RecipeBenchActions.Snapshot(RecipeBenchRealCatalog());
            RecipeBenchSession s = new RecipeBenchSession();
            Check.False(s.IsOpen, "closed at start");
            s.Open();
            Check.True(s.IsOpen, "open");
            Check.Equal("", s.BaseProductId, "no base at open");
            Check.Equal(0, s.SelectedSlot, "slot 0 selected");
            Check.Equal(0, s.CountMixIns(), "no mix-ins");
            Check.Equal(0, s.ChosenIngredients().Count, "chosen empty");
            Check.False(s.IsTyping, "not typing");
            Check.Equal("", s.Feedback, "no feedback");

            // cycling slot 0 through "" + 12 sorted products
            List<string> products = snap.ProductIds();
            Check.Equal(12, products.Count, "12 products in snapshot");
            Check.Equal("blocks", products[0], "first product sorted = blocks");
            Check.Equal("tabs", products[11], "last product sorted = tabs");
            Check.True(s.Cycle(1, snap), "cycle right on empty base -> first product");
            Check.Equal("blocks", s.BaseProductId, "base blocks");
            Check.True(s.Cycle(-1, snap), "cycle left from first -> empty");
            Check.Equal("", s.BaseProductId, "base back to empty");
            Check.True(s.Cycle(-1, snap), "cycle left from empty -> wraps to last product");
            Check.Equal("tabs", s.BaseProductId, "base tabs");
            Check.True(s.Cycle(1, snap), "cycle right from last -> wraps to empty");
            Check.Equal("", s.BaseProductId, "base empty again");
            s.SetBase("elixir");
            Check.Equal("elixir", s.BaseProductId, "SetBase elixir");
            Check.False(s.SetBase("elixir"), "SetBase same returns false");
            Check.Equal("", s.Cycle(0, snap) ? "x" : "", "direction 0 no change");
            Check.False(s.Cycle(0, snap), "direction 0 returns false");
            Check.False(s.Cycle(1, null), "null catalog no change");

            // slots 1..3 cycle ingredients
            Check.True(s.MoveSlot(1), "move down to slot 1");
            Check.Equal(1, s.SelectedSlot, "slot 1");
            List<string> ings = snap.IngredientIds();
            Check.Equal(44, ings.Count, "44 ingredients in snapshot");
            Check.Equal("amber_drop", ings[0], "first ingredient sorted = amber_drop");
            Check.Equal("velvet_dust", ings[43], "last ingredient sorted = velvet_dust");
            Check.True(s.Cycle(1, snap), "cycle right on empty mix-in");
            Check.Equal("amber_drop", s.MixInAt(1), "mix-in 1 amber_drop");
            Check.True(s.Cycle(-1, snap), "cycle left -> empty");
            Check.Equal("", s.MixInAt(1), "mix-in 1 empty");
            Check.True(s.Cycle(-1, snap), "cycle left from empty wraps");
            Check.Equal("velvet_dust", s.MixInAt(1), "mix-in 1 velvet_dust");
            s.SetMixIn(1, "soda");
            s.SetMixIn(2, "chili_honey");
            Check.Equal("soda", s.MixInAt(1), "mix-in 1 soda");
            Check.Equal("chili_honey", s.MixInAt(2), "mix-in 2 chili_honey");
            Check.Equal("", s.MixInAt(3), "mix-in 3 empty");
            Check.Equal("", s.MixInAt(0), "mix-in 0 does not exist");
            Check.Equal(2, s.CountMixIns(), "2 mix-ins");
            Check.Seq(new[] { "soda", "chili_honey" }, s.ChosenIngredients(), "ChosenIngredients slot order");
            Check.False(s.SetMixIn(0, "soda"), "slot 0 is not a mix-in slot");
            Check.False(s.SetMixIn(4, "soda"), "slot 4 out of range");

            // remove
            s.SelectSlot(1);
            Check.True(s.RemoveActive(), "remove mix-in 1");
            Check.Equal("", s.MixInAt(1), "mix-in 1 cleared");
            Check.False(s.RemoveActive(), "remove again -> false (already empty)");
            Check.Seq(new[] { "chili_honey" }, s.ChosenIngredients(), "only slot 2 left");
            s.SelectSlot(0);
            Check.False(s.RemoveActive(), "slot 0 cannot be removed");
            Check.Equal("elixir", s.BaseProductId, "base kept");
            Check.True(s.MoveSlot(-1) == false, "move up from slot 0 no-op");
            s.SelectSlot(99);
            Check.Equal(3, s.SelectedSlot, "select clamps to 3");
            Check.False(s.MoveSlot(1), "move down at 3 no-op");
            s.SelectSlot(-7);
            Check.Equal(0, s.SelectedSlot, "select clamps to 0");
            Check.Equal("chili_honey", s.MixInAt(2), "slot 2 mix-in kept");

            // batch name typing / commit / cancel
            s.CommitBatchName("  Spur   Special  ");
            Check.Equal("Spur Special", s.BatchName, "CommitBatchName trims + collapses");
            s.SetBatchNameTyping("Old  Name ");
            Check.Equal("Old Name ", s.BatchName, "SetBatchNameTyping keeps trailing space (live edit)");
            s.BeginTyping();
            Check.True(s.IsTyping, "typing true");
            Check.Equal("NEW NAME", s.EndTyping(true, "  NEW NAME  "), "EndTyping commit sanitizes");
            Check.False(s.IsTyping, "typing false after commit");
            Check.Equal("NEW NAME", s.BatchName, "committed name");
            s.BeginTyping();
            Check.Equal("restores", s.EndTyping(false, "discard me") == "NEW NAME" ? "restores" : "x", "EndTyping cancel restores previous name");
            Check.Equal("NEW NAME", s.BatchName, "cancelled name restored");
            Check.False(s.IsTyping, "typing false after cancel");
            // EndTyping without BeginTyping does not change the name
            Check.Equal("NEW NAME", s.EndTyping(true, "ignored"), "EndTyping when not typing keeps the name");

            // feedback clip + flags
            s.SetFeedback(new string('e', 70), true);
            Check.Equal(48, s.Feedback.Length, "feedback clipped 48");
            Check.True(s.FeedbackIsError, "error flag");
            s.SetFeedback("Mixed 1 \u00D7 House Elixir \u2014 Flaming \u2192 Wired (Q100).", false);
            Check.Equal("Mixed 1 \u00D7 House Elixir \u2014 Flaming \u2192 Wired (Q100).", s.Feedback, "feedback success");
            Check.False(s.FeedbackIsError, "not error");
            s.SetFeedback("", true);
            Check.False(s.FeedbackIsError, "empty feedback clears error flag");
            s.SetFeedback("x", true);
            s.ClearFeedback();
            Check.Equal("", s.Feedback, "ClearFeedback");

            // close resets everything
            s.Close();
            Check.False(s.IsOpen, "closed");
            Check.Equal("", s.BaseProductId, "base cleared");
            Check.Equal("", s.MixIn2, "mix-ins cleared");
            Check.Equal("", s.BatchName, "name cleared");
            Check.Equal(0, s.SelectedSlot, "slot reset");
            Check.Equal("", s.Feedback, "feedback cleared");
        }

        // ------------------------------------------------------------------ 8. StartMix on real Core

        private static void RecipeBench_RealCore_StartMix_Success_Stock_Feedback_Bottle()
        {
            WorldCatalog catalog;
            GameManager gm = RecipeBenchNewGame(out catalog);
            Check.True(gm.AddIngredient("soda", 12).success, "fixture soda x12");
            Check.True(gm.AddIngredient("chili_honey", 1).success, "fixture chili_honey x1");
            Check.True(gm.AddIngredient("ghost_pepper", 1).success, "fixture ghost_pepper x1");

            RecipeBenchCatalog snap = RecipeBenchActions.Snapshot(catalog);
            RecipeBenchSession s = new RecipeBenchSession();
            s.Open();
            s.SetBase("elixir");
            s.SetMixIn(1, "chili_honey");
            s.SetMixIn(2, "ghost_pepper");
            List<string> chosen = s.ChosenIngredients();
            RecipeBenchPrediction pred = RecipeBenchActions.Predict(catalog, gm.Config, s);
            Check.True(pred.valid, "session prediction valid");
            Check.Equal("", RecipeBenchActions.Validate(gm, s, snap, pred), "session ready: no refusal");
            Check.Equal(2, RecipeBenchActions.AvailableFor(gm, chosen), "AvailableFor 2 of 2");
            Check.Equal(2, RecipeBenchActions.TotalNeed(chosen), "TotalNeed 2");
            Check.Equal("Ingredients in stock: 2 / 2", RecipeBenchFormat.StockLine(RecipeBenchActions.AvailableFor(gm, chosen), RecipeBenchActions.TotalNeed(chosen)), "stock line ready");

            string fb;
            MixResult mix = RecipeBenchActions.StartMix(gm, s, out fb);
            Check.True(mix != null && mix.valid, "StartMix returned the valid MixResult: " + fb);
            Check.Equal("Mixed 1 \u00D7 House Elixir \u2014 Flaming \u2192 Wired (Q100).", fb, "StartMix success feedback");
            Check.True(fb.Length <= 48, "feedback <= 48");
            Check.Equal("wired", mix.resolvedEffectId, "mix resolved wired");
            Check.Equal(1, mix.mutationDepth, "mix mutation depth 1 (Flaming + Ghost Pepper -> Wired)");
            Check.Equal(0, gm.GetIngredientCount("chili_honey"), "chili_honey consumed (1 -> 0)");
            Check.Equal(0, gm.GetIngredientCount("ghost_pepper"), "ghost_pepper consumed (1 -> 0)");
            Check.Equal(12, gm.GetIngredientCount("soda"), "soda untouched");
            Check.Equal(1, gm.BottleCount, "one bottle carried");
            List<BottleStock> bottles = BenchBottles(gm);
            Check.Equal(1, bottles.Count, "one bottle stack");
            Check.Equal("elixir", bottles[0].productId, "bottle product elixir");
            Check.Equal(1, bottles[0].count, "bottle count 1");
            Check.Equal(100, bottles[0].qualityPercent, "bottle quality 100");
            Check.Equal("loose", bottles[0].packageTier, "bottle tier loose");
            Check.Seq(new[] { "chili_honey", "ghost_pepper" }, bottles[0].ingredientIds, "bottle keeps the recipe ingredients");
            MixResult stored = MixCalculator.EvaluateAtTick(bottles[0].ToMixedBatch(), gm.Config, catalog, gm.State.tickIndex);
            Check.True(stored.valid, "stored bottle re-evaluates");
            Check.Equal("wired", stored.resolvedEffectId, "stored bottle resolves to Wired");
        }

        // ------------------------------------------------------------------ 9. named + repeated + duplicate + no effect

        private static void RecipeBench_RealCore_StartMix_Named_Repeated_Duplicate_NoEffect()
        {
            WorldCatalog catalog;
            GameManager gm = RecipeBenchNewGame(out catalog);
            Check.True(gm.AddIngredient("chili_honey", 3).success, "fixture chili_honey x3");
            Check.True(gm.AddIngredient("ghost_pepper", 3).success, "fixture ghost_pepper x3");
            Check.True(gm.AddIngredient("soda", 4).success, "fixture soda x4");
            Check.True(gm.AddIngredient("seed_clone", 1).success, "fixture seed_clone x1");

            RecipeBenchSession s = new RecipeBenchSession();
            s.Open();
            s.SetBase("elixir");
            s.SetMixIn(1, "chili_honey");
            s.SetMixIn(2, "ghost_pepper");
            s.CommitBatchName("  Spur Special  ");
            string fb;
            MixResult first = RecipeBenchActions.StartMix(gm, s, out fb);
            Check.True(first != null, "named mix ok");
            Check.Equal("Mixed 'Spur Special' \u2014 Flaming \u2192 Wired (Q100).", fb, "named feedback uses the batch name");
            Check.Equal(1, gm.BottleCount, "one bottle after first mix");
            Check.Equal(2, gm.GetIngredientCount("chili_honey"), "chili_honey 3 -> 2");
            Check.Equal(2, gm.GetIngredientCount("ghost_pepper"), "ghost_pepper 3 -> 2");

            // repeat the same recipe (slots kept) -> merges into the same bottle stack
            MixResult second = RecipeBenchActions.StartMix(gm, s, out fb);
            Check.True(second != null, "second mix ok");
            Check.Equal("Mixed 'Spur Special' \u2014 Flaming \u2192 Wired (Q100).", fb, "same feedback again");
            Check.Equal(2, gm.BottleCount, "two bottles carried");
            List<BottleStock> bottles = BenchBottles(gm);
            Check.Equal(1, bottles.Count, "same key merged into one stack");
            Check.Equal(2, bottles[0].count, "stack count 2");
            Check.Equal(1, gm.GetIngredientCount("chili_honey"), "chili_honey 2 -> 1");
            Check.Equal(1, gm.GetIngredientCount("ghost_pepper"), "ghost_pepper 2 -> 1");

            // duplicate mix-in: Bourbon + Soda + Soda needs 2 soda, consumes 2, feedback uses product name
            RecipeBenchSession dup = new RecipeBenchSession();
            dup.Open();
            dup.SetBase("bourbon");
            dup.SetMixIn(1, "soda");
            dup.SetMixIn(2, "soda");
            int sodaBefore = gm.GetIngredientCount("soda");
            Check.Equal(4, sodaBefore, "soda fixture 4");
            RecipeBenchPrediction dupPred = RecipeBenchActions.Predict(catalog, gm.Config, dup);
            Check.True(dupPred.valid, "dup recipe valid");
            Check.Equal(2, RecipeBenchActions.TotalNeed(dup.ChosenIngredients()), "dup needs 2 soda");
            Check.Equal("Uses 2 \u00D7 Soda Pop", RecipeBenchFormat.UsesLine(RecipeBenchActions.Snapshot(catalog), dup.ChosenIngredients()), "dup uses line");
            MixResult dupMix = RecipeBenchActions.StartMix(gm, dup, out fb);
            Check.True(dupMix != null, "dup mix ok: " + fb);
            Check.Equal("Mixed 1 \u00D7 Small-batch bourbon \u2014 Sugared (Q100).", fb, "dup feedback (47 chars)");
            Check.Equal(2, gm.GetIngredientCount("soda"), "soda 4 -> 2 (two units consumed)");
            Check.Equal(3, gm.BottleCount, "now three bottles (two elixir + one bourbon)");

            // no-effect mix-in: elixir + seed_clone -> "no effect" feedback, bottle stored, seed consumed
            RecipeBenchSession noFx = new RecipeBenchSession();
            noFx.Open();
            noFx.SetBase("elixir");
            noFx.SetMixIn(1, "seed_clone");
            MixResult noFxMix = RecipeBenchActions.StartMix(gm, noFx, out fb);
            Check.True(noFxMix != null, "no-effect mix ok: " + fb);
            Check.Equal("Mixed 1 \u00D7 House Elixir \u2014 no effect (Q100).", fb, "no-effect feedback");
            Check.Equal(0, gm.GetIngredientCount("seed_clone"), "seed_clone consumed");
            Check.Equal(4, gm.BottleCount, "four bottles carried");

            // stock exhausted -> refusal, no bottle added, no consumption
            gm.TryConsumeIngredient("soda", gm.GetIngredientCount("soda"));
            Check.Equal(0, gm.GetIngredientCount("soda"), "soda empty");
            int before = gm.BottleCount;
            MixResult refused = RecipeBenchActions.StartMix(gm, dup, out fb);
            Check.True(refused == null, "refused when out of stock");
            Check.Equal("No Soda Pop in stock.", fb, "out-of-stock refusal copy");
            Check.Equal(before, gm.BottleCount, "no bottle added on refusal");
            Check.Equal(0, gm.GetIngredientCount("soda"), "stock not negative");
        }

        // ------------------------------------------------------------------ 10. refusals + no side effects

        private static void RecipeBench_RealCore_Refusals_Order_NoStock_HotbarFull_NoConsume()
        {
            WorldCatalog catalog;
            GameManager gm = RecipeBenchNewGame(out catalog);
            RecipeBenchCatalog snap = RecipeBenchActions.Snapshot(catalog);

            // validation order: base -> mix-in -> recipe -> stock -> hotbar
            Check.Equal("Pick a base product.", RecipeBenchActions.Validate(gm, "", new List<string> { "soda" }, snap, null), "empty base first");
            Check.Equal("Pick a base product.", RecipeBenchActions.Validate(gm, "nope", new List<string> { "soda" }, snap, RecipeBenchActions.Predict(catalog, gm.Config, "nope", new List<string> { "soda" })), "unknown base");
            Check.Equal("Add at least 1 mix-in.", RecipeBenchActions.Validate(gm, "elixir", null, snap, RecipeBenchActions.Predict(catalog, gm.Config, "elixir", null)), "no mix-in with valid base");
            Check.Equal("Add at least 1 mix-in.", RecipeBenchActions.Validate(gm, "elixir", new List<string> { "", "" }, snap, RecipeBenchActions.Predict(catalog, gm.Config, "elixir", new List<string> { "", "" })), "blank mix-ins treated as none");

            // stock refusals (with a valid recipe)
            RecipeBenchPrediction p = RecipeBenchActions.Predict(catalog, gm.Config, "elixir", new List<string> { "soda", "chili_honey" });
            Check.True(p.valid, "elixir + soda + chili_honey valid");
            Check.Equal("No Soda Pop in stock.", RecipeBenchActions.Validate(gm, "elixir", new List<string> { "soda", "chili_honey" }, snap, p), "first missing ingredient named");
            Check.True(gm.AddIngredient("soda", 1).success, "fixture soda 1");
            Check.Equal("No Chili Honey in stock.", RecipeBenchActions.Validate(gm, "elixir", new List<string> { "soda", "chili_honey" }, snap, p), "second missing ingredient named");
            Check.True(gm.AddIngredient("chili_honey", 1).success, "fixture chili_honey 1");
            Check.Equal("", RecipeBenchActions.Validate(gm, "elixir", new List<string> { "soda", "chili_honey" }, snap, p), "ready once stocked");

            // StartMix refusal (no stock) leaves stock and bottles untouched
            RecipeBenchSession s = new RecipeBenchSession();
            s.Open();
            s.SetBase("elixir");
            s.SetMixIn(1, "soda");
            s.SetMixIn(2, "soda"); // needs 2 soda, only 1 in stock
            RecipeBenchPrediction p2 = RecipeBenchActions.Predict(catalog, gm.Config, s);
            Check.Equal("Need 2 \u00D7 Soda Pop \u2014 1 in stock.", RecipeBenchActions.Validate(gm, s, snap, p2), "partial stock refusal");
            string fb;
            MixResult refused = RecipeBenchActions.StartMix(gm, s, out fb);
            Check.True(refused == null, "partial stock refused");
            Check.Equal("Need 2 \u00D7 Soda Pop \u2014 1 in stock.", fb, "partial stock feedback");
            Check.Equal(1, gm.GetIngredientCount("soda"), "soda not consumed on refusal");
            Check.Equal(0, gm.BottleCount, "no bottle on refusal");

            // hotbar full: 8 slots filled with distinct bottles (20 packs each = 160 = BottleCapacity)
            string[] products = { "blocks", "caps", "chips", "elixir", "envelopes", "herb", "packs", "parts" };
            for (int i = 0; i < products.Length; i++)
            {
                BottleStock stock = new BottleStock(products[i], null, 100, 20);
                CoreResult add = gm.TryAddBottle(stock, -1);
                Check.True(add.success, "fixture fill hotbar slot " + i + " (" + products[i] + "): " + add.error);
            }
            Check.Equal(8, BenchBottles(gm).Count, "fixture: 8 hotbar slots used");
            Check.Equal(gm.BottleCapacity, gm.BottleCount, "fixture: hotbar at BottleCapacity");
            Check.Equal(8, gm.Config.hotbarSlots, "config hotbarSlots 8");
            // recipe that would merge into an existing stack would still fit, but this new key does not
            Check.True(gm.AddIngredient("soda", 3).success, "fixture soda x3");
            RecipeBenchSession full = new RecipeBenchSession();
            full.Open();
            full.SetBase("bourbon");
            full.SetMixIn(1, "soda");
            RecipeBenchPrediction pFull = RecipeBenchActions.Predict(catalog, gm.Config, full);
            Check.True(pFull.valid, "bourbon + soda valid");
            Check.False(RecipeBenchActions.HotbarHasRoom(gm, pFull), "new key does not fit a full hotbar");
            Check.Equal(RecipeBenchFormat.HotbarFull, RecipeBenchActions.Validate(gm, full, snap, pFull), "hotbar full refusal");
            int sodaBefore = gm.GetIngredientCount("soda");
            refused = RecipeBenchActions.StartMix(gm, full, out fb);
            Check.True(refused == null, "hotbar full refused");
            Check.Equal("Hotbar full \u2014 no room for the batch.", fb, "hotbar full feedback");
            Check.Equal(sodaBefore, gm.GetIngredientCount("soda"), "ingredients not consumed when hotbar is full");
            Check.Equal(8, BenchBottles(gm).Count, "hotbar slots unchanged");

            // same-key stack with room -> fits even at 8 slots / 160 packs? (20 in the elixir slot -> full key slot)
            // Free one pack from the elixir slot: consume 1 elixir from the hotbar -> 159 packs, slot count still 8.
            // Rebuild a clean fixture for the merge-room case in the next test.
        }

        // ------------------------------------------------------------------ 11. hotbar same-key merge room

        private static void RecipeBench_RealCore_Hotbar_SameKeyMerge_Fits_FullSlotRefused()
        {
            WorldCatalog catalog;
            GameManager gm = RecipeBenchNewGame(out catalog);
            RecipeBenchCatalog snap = RecipeBenchActions.Snapshot(catalog);
            // 7 full slots (20 each) + 1 elixir slot with 19 of the elixir+soda recipe (same key as the mix result)
            gm.TryAddBottle(new BottleStock("blocks", null, 100, 20), -1);
            gm.TryAddBottle(new BottleStock("caps", null, 100, 20), -1);
            gm.TryAddBottle(new BottleStock("chips", null, 100, 20), -1);
            gm.TryAddBottle(new BottleStock("envelopes", null, 100, 20), -1);
            gm.TryAddBottle(new BottleStock("herb", null, 100, 20), -1);
            gm.TryAddBottle(new BottleStock("packs", null, 100, 20), -1);
            gm.TryAddBottle(new BottleStock("parts", null, 100, 20), -1);
            gm.TryAddBottle(new BottleStock("elixir", new[] { "soda" }, 100, 19), -1);
            Check.Equal(8, BenchBottles(gm).Count, "fixture: 8 slots (one at 19)");
            Check.Equal(159, gm.BottleCount, "fixture: 159 packs of 160");
            Check.True(gm.AddIngredient("soda", 1).success, "fixture soda 1");

            RecipeBenchSession s = new RecipeBenchSession();
            s.Open();
            s.SetBase("elixir");
            s.SetMixIn(1, "soda");
            RecipeBenchPrediction pred = RecipeBenchActions.Predict(catalog, gm.Config, s);
            Check.True(pred.valid, "elixir + soda valid");
            Check.True(RecipeBenchActions.HotbarHasRoom(gm, pred), "same-key merge room fits (19 -> 20) even with 8 slots used");
            Check.Equal("", RecipeBenchActions.Validate(gm, s, snap, pred), "ready to mix");
            string fb;
            MixResult mix = RecipeBenchActions.StartMix(gm, s, out fb);
            Check.True(mix != null, "merge-fit mix ok: " + fb);
            Check.Equal("Mixed 1 \u00D7 House Elixir \u2014 Sugared (Q100).", fb, "feedback for elixir + soda");
            Check.Equal(160, gm.BottleCount, "hotbar now 160 packs");
            Check.Equal(8, BenchBottles(gm).Count, "still 8 slots (merged into the same-key slot)");
            Check.Equal(20, BenchBottles(gm)[7].count, "elixir slot 19 -> 20");
            Check.Equal(0, gm.GetIngredientCount("soda"), "soda consumed");

            // now a different key cannot fit: slot full and no room
            Check.True(gm.AddIngredient("chili_honey", 1).success, "fixture chili_honey");
            RecipeBenchSession other = new RecipeBenchSession();
            other.Open();
            other.SetBase("elixir");
            other.SetMixIn(1, "chili_honey");
            RecipeBenchPrediction pOther = RecipeBenchActions.Predict(catalog, gm.Config, other);
            Check.False(RecipeBenchActions.HotbarHasRoom(gm, pOther), "different key refused at 160/160");
            Check.Equal(RecipeBenchFormat.HotbarFull, RecipeBenchActions.Validate(gm, other, snap, pOther), "hotbar full copy");
            int chiliBefore = gm.GetIngredientCount("chili_honey");
            MixResult refused = RecipeBenchActions.StartMix(gm, other, out fb);
            Check.True(refused == null, "refused");
            Check.Equal("Hotbar full \u2014 no room for the batch.", fb, "feedback");
            Check.Equal(chiliBefore, gm.GetIngredientCount("chili_honey"), "chili_honey not consumed");
        }

        // ------------------------------------------------------------------ 12. null safety

        private static void RecipeBench_NoGame_NullSafety_EveryEntryPoint()
        {
            SetInstance(null);
            string fb;
            Check.True(RecipeBenchActions.StartMix(null, "elixir", new List<string> { "soda" }, "", out fb) == null, "StartMix null gm -> null");
            Check.Equal("No run active.", fb, "StartMix null gm feedback");

            Check.True(RecipeBenchActions.StartMix(null, (RecipeBenchSession)null, out fb) == null, "StartMix null gm + null session");
            Check.Equal("No run active.", fb, "feedback null session");

            // blank GameManager (no NewGame): State null
            GameManager blank = new GameManager(NewConfig(), NewCatalog());
            Check.Equal("No run active.", RecipeBenchActions.Validate(blank, "elixir", new List<string> { "soda" }, RecipeBenchActions.Snapshot(blank.Catalog), null), "blank manager -> No run active.");
            Check.True(RecipeBenchActions.StartMix(blank, "elixir", new List<string> { "soda" }, "", out fb) == null, "blank manager StartMix null");
            Check.Equal("No run active.", fb, "blank manager feedback");
            Check.True(RecipeBenchActions.StartMix(blank, (RecipeBenchSession)null, out fb) == null, "blank manager null session");
            Check.Equal("No run active.", RecipeBenchActions.Validate(null, (RecipeBenchSession)null, null, null), "Validate null everything");

            // null session StartMix with a live game
            WorldCatalog catalog;
            GameManager gm = RecipeBenchNewGame(out catalog);
            Check.True(RecipeBenchActions.StartMix(gm, (RecipeBenchSession)null, out fb) == null, "live gm + null session -> null");
            Check.Equal("No run active.", fb, "live gm + null session feedback");
            Check.Equal(0, gm.GetIngredientCount("soda"), "nothing consumed");

            // null prediction / snapshot never throw
            Check.Equal("No run active.", RecipeBenchActions.Validate(gm, "elixir", new List<string> { "soda" }, null, null), "null snapshot -> No run active.");
            Check.Equal("Can't mix that recipe.", RecipeBenchActions.Validate(gm, "elixir", new List<string> { "soda" }, RecipeBenchActions.Snapshot(catalog), null), "null prediction after base/mix-in checks -> InvalidRecipe");
            Check.False(RecipeBenchActions.HotbarHasRoom(gm, null), "HotbarHasRoom null prediction false");
            Check.False(RecipeBenchActions.HotbarHasRoom(null, new RecipeBenchPrediction()), "HotbarHasRoom null gm false");
            Check.Equal(0, RecipeBenchActions.AvailableFor(null, new List<string> { "soda" }), "AvailableFor null gm 0");
            Check.Equal(0, RecipeBenchActions.AvailableFor(gm, null), "AvailableFor null ids 0");
            Check.Equal("No run active.", RecipeBenchActions.Validate(null, "elixir", new List<string> { "soda" }, RecipeBenchActions.Snapshot(catalog), RecipeBenchActions.Predict(catalog, NewConfig(), "elixir", new List<string> { "soda" })), "Validate null gm");
            Check.Equal("Pick a base product.", RecipeBenchActions.Validate(gm, null, null, RecipeBenchActions.Snapshot(catalog), null), "Validate null base -> Pick a base product.");
            Check.Equal(0, RecipeBenchFormat.PreviewLines(null, null).Count, "PreviewLines null safe");
            Check.Equal(4, RecipeBenchFormat.BuildSlots(null, null, null).Count, "BuildSlots null safe");
            Check.Equal(0, RecipeBenchActions.Snapshot(null).products.Count, "Snapshot null safe");
            Check.Equal(RecipeBenchFormat.NoStock(""), RecipeBenchFormat.NoStock(null), "NoStock null safe");
            Check.Equal("Need 0 \u00D7  \u2014 0 in stock.", RecipeBenchFormat.ShortStock(null, -1, -2), "ShortStock null / negative safe");
            Check.Equal("Too many mix-ins \u2014 max 0.", RecipeBenchFormat.TooManyMixIns(-3), "TooManyMixIns negative safe");
        }

        // ------------------------------------------------------------------ 13. LabBenchInteractable hook

        private static void RecipeBench_LabBenchHook_Reflection_Open_Decline_Flag_NoScreen()
        {
            // 1. screen in the scene -> Interact opens the bench and does NOT upgrade the lab
            GameManager gm = NewGame();
            SetInstance(gm);
            Own(gm, "ashford_grow");
            LabBenchInteractable bench = Attach<LabBenchInteractable>("LabBench");
            SetField(bench, "siteId", "ashford_grow");
            Underlord.UI.RecipeBenchUI screen = Attach<Underlord.UI.RecipeBenchUI>("RecipeBenchUI");
            Check.Equal("Upgrade lab \u2014 $150 dirty", bench.GetPromptText(), "prompt unchanged before Interact");
            int dirtyBefore = gm.State.player.dirtyCash;
            bench.Interact();
            Check.Equal(1, screen.Opened.Count, "OpenForBench invoked once");
            Check.True(ReferenceEquals(screen.Opened[0], bench), "OpenForBench received the bench");
            Check.True(bench.LastResult.success, "screen open -> LastResult success");
            Check.Equal("", bench.LastError, "no LastError when the screen opened");
            BusinessState biz = gm.State.FindBusiness("ashford_grow", out _);
            Check.Equal(0, biz.labLevel, "lab NOT upgraded when the screen took over");
            Check.Equal(dirtyBefore, gm.State.player.dirtyCash, "dirty cash untouched when the screen took over");

            // 2. screen declines (OpenForBench returns false) -> legacy upgrade runs
            screen.ReturnValue = false;
            bench.Interact();
            Check.Equal(2, screen.Opened.Count, "screen tried again");
            Check.True(bench.LastResult.success, "legacy upgrade ok when screen declines");
            Check.Equal(1, biz.labLevel, "lab upgraded to level 1");
            Check.Equal(dirtyBefore - 150, gm.State.player.dirtyCash, "legacy upgrade spent $150 dirty");

            // 3. flag off -> legacy upgrade even with a screen in the scene
            SetInstance(null);
            UnityEngine.Object.SceneObjects.Clear();
            GameManager gm2 = NewGame();
            SetInstance(gm2);
            Own(gm2, "ashford_grow");
            LabBenchInteractable bench2 = Attach<LabBenchInteractable>("LabBench2");
            SetField(bench2, "siteId", "ashford_grow");
            SetField(bench2, "openScreenOnInteract", false);
            Underlord.UI.RecipeBenchUI screen2 = Attach<Underlord.UI.RecipeBenchUI>("RecipeBenchUI2");
            bench2.Interact();
            Check.Equal(0, screen2.Opened.Count, "flag off: screen not called");
            Check.Equal(1, gm2.State.FindBusiness("ashford_grow", out _).labLevel, "flag off: legacy lab upgrade");
            Check.True(bench2.LastResult.success, "flag off: legacy result ok");

            // 4. no screen in the scene at all -> legacy upgrade (existing behaviour)
            SetInstance(null);
            UnityEngine.Object.SceneObjects.Clear();
            GameManager gm3 = NewGame();
            SetInstance(gm3);
            Own(gm3, "ashford_grow");
            LabBenchInteractable bench3 = Attach<LabBenchInteractable>("LabBench3");
            SetField(bench3, "siteId", "ashford_grow");
            bench3.Interact();
            Check.Equal(1, gm3.State.FindBusiness("ashford_grow", out _).labLevel, "no screen: legacy lab upgrade");
            Check.True(bench3.LastResult.success, "no screen: legacy result ok");
            Check.Equal(350, gm3.State.player.dirtyCash, "no screen: $150 spent (500 -> 350)");

            // 5. no game -> unchanged error
            SetInstance(null);
            LabBenchInteractable bench4 = Attach<LabBenchInteractable>("LabBench4");
            bench4.Interact();
            Check.False(bench4.LastResult.success, "no game refused");
            Check.Equal("no active game", bench4.LastError, "no game error unchanged");
        }

        // ------------------------------------------------------------------ 13b. pour order (order-sensitive mixing)

        /// <summary>Real seeded catalog + the documented 9-pair reaction table applied in memory (the .asset files carry reactionPartnerId/reactionBonusValue only after main re-runs CoreDataSeeder.Seed; docs/design/mixing-order.md).</summary>
        private static WorldCatalog RecipeBenchOrderCatalog()
        {
            WorldCatalog c = RecipeBenchRealCatalog();
            RecipeBenchSetReaction(c, "chili_honey", "hot_sauce", 6);
            RecipeBenchSetReaction(c, "blue_lotus", "cloud_berry", 5);
            RecipeBenchSetReaction(c, "mint_shiver", "blue_lotus", 5);
            RecipeBenchSetReaction(c, "energy_drink", "jitter_bean", 5);
            RecipeBenchSetReaction(c, "gasoline", "ember_root", 5);
            RecipeBenchSetReaction(c, "ember_root", "chili_honey", 4);
            RecipeBenchSetReaction(c, "honey_resin", "bloom_tonic", 4);
            RecipeBenchSetReaction(c, "copper_sulfate", "flu_medicine", -3);
            RecipeBenchSetReaction(c, "glow_cap", "soda", -4);
            return c;
        }

        private static void RecipeBenchSetReaction(WorldCatalog c, string ingredientId, string partnerId, int bonus)
        {
            IngredientData ing = c != null ? c.FindIngredient(ingredientId) : null;
            Check.True(ing != null, "order fixture ingredient present: " + ingredientId);
            if (ing == null) return;
            ing.reactionPartnerId = partnerId;
            ing.reactionBonusValue = bonus;
        }

        private static void RecipeBench_Order_Format_Note_Price_Tone_And_Feedback()
        {
            // copy / budgets
            Check.Equal(72, RecipeBenchFormat.OrderLineMaxChars, "order line max 72");
            Check.Equal("Pour order: ", RecipeBenchFormat.OrderLinePrefix, "order line prefix");
            Check.Equal("Pour order matters \u2014 some pairs react (+$) or clash (\u2212$)", RecipeBenchFormat.OrderHint, "OrderHint copy");
            Check.True(RecipeBenchFormat.OrderHint.Length <= 64, "OrderHint <= 64 chars (" + RecipeBenchFormat.OrderHint.Length + ")");
            Check.Equal("Pour order matters \u2014 some pairs react (+$) or clash (\u2212$)".Length, RecipeBenchFormat.OrderHint.Length, "OrderHint length 56");

            // reaction (+$6): note + tone + bonus line + price breakdown
            RecipeOrderView react = RecipeBenchFormat.OrderView("Reaction: Chili Honey before Hot Sauce (+$6)", "reaction", 6, 34);
            Check.True(react.hasOrder && react.hasNote && react.hasBonus, "reaction view flags");
            Check.Equal(RecipeBenchFormat.OrderToneReaction, react.tone, "reaction tone");
            Check.Equal("Pour order: Reaction: Chili Honey before Hot Sauce (+$6)", react.line, "reaction note line");
            Check.Equal("Order bonus +$6", react.bonusLine, "reaction bonus line");
            Check.Equal("Price $34 (incl. +$6 order bonus)", react.priceLine, "reaction price line");
            Check.Equal(34, react.price, "price includes the bonus");
            Check.Equal(28, react.priceWithoutOrder, "price without the order delta");
            Check.Equal("reaction", react.orderRuleId, "rule id kept");

            // clash (-$3): muted-red tone token, "Order clash -$3", "(incl. -$3 order clash)"
            RecipeOrderView clash = RecipeBenchFormat.OrderView("Clash: Copper Sulfate before Flu Medicine (-$3)", "reaction_clash", -3, 21);
            Check.Equal(RecipeBenchFormat.OrderToneClash, clash.tone, "clash tone");
            Check.Equal("Pour order: Clash: Copper Sulfate before Flu Medicine (-$3)", clash.line, "clash note line");
            Check.Equal("Order clash -$3", clash.bonusLine, "clash bonus line");
            Check.Equal("Price $21 (incl. -$3 order clash)", clash.priceLine, "clash price line");
            Check.Equal(24, clash.priceWithoutOrder, "clash price without the order delta");
            Check.True(clash.hasBonus && clash.bonus == -3, "clash bonus -3");

            // tie only (dominant_tie, no value change): muted tone, plain price line, note still shown
            RecipeOrderView tie = RecipeBenchFormat.OrderView("Tie: Hot Sauce added first sets the dominant effect", "dominant_tie", 0, 28);
            Check.Equal(RecipeBenchFormat.OrderToneTie, tie.tone, "tie tone");
            Check.True(tie.hasOrder && tie.hasNote, "tie has order + note");
            Check.False(tie.hasBonus, "tie: no bonus");
            Check.Equal("", tie.bonusLine, "tie: no bonus line");
            Check.Equal("Price $28", tie.priceLine, "tie: plain price line");
            Check.Equal("Pour order: Tie: Hot Sauce added first sets the dominant effect", tie.line, "tie note line");

            // rule-id parsing: comma-joined tokens, reaction + dominant_tie -> reaction
            Check.Equal(RecipeBenchFormat.OrderToneReaction, RecipeBenchFormat.OrderTone("reaction,dominant_tie", 6, "Reaction: X (+$6); Tie: Y"), "reaction+tie -> reaction");
            Check.Equal(RecipeBenchFormat.OrderToneClash, RecipeBenchFormat.OrderTone("reaction,reaction_clash", -1, "Reaction: X (+$5); Clash: Y (-$6)"), "negative bonus with both rules -> clash");
            Check.Equal(RecipeBenchFormat.OrderToneTie, RecipeBenchFormat.OrderTone("dominant_tie", 0, "Tie: X added first sets the dominant effect"), "dominant_tie -> tie");
            Check.Equal("", RecipeBenchFormat.OrderTone("", 0, ""), "no rule -> empty tone");

            // omitted: no note / rule / bonus -> no order line, plain price line
            RecipeOrderView none = RecipeBenchFormat.OrderView("", "", 0, 28);
            Check.False(none.hasOrder, "no order rule: hasOrder false");
            Check.Equal("", none.line, "no note -> empty line");
            Check.Equal("", none.bonusLine, "no bonus -> empty bonus line");
            Check.Equal("Price $28", none.priceLine, "no order -> plain price line");
            Check.Equal(28, none.priceWithoutOrder, "no order -> priceWithoutOrder == price");
            Check.Equal("", RecipeBenchFormat.OrderView("", "", 0, 0).priceLine, "price 0 -> empty price line");
            Check.Equal("", RecipeBenchFormat.OrderLine("   "), "blank note -> empty order line");
            Check.Equal("", RecipeBenchFormat.OrderBonusLine(0), "zero bonus -> empty bonus line");

            // null safety + clipping
            RecipeOrderView nullView = RecipeBenchFormat.OrderView(null, null, 0, 10);
            Check.False(nullView.hasOrder, "null-safe empty order view");
            Check.Equal("Price $10", nullView.priceLine, "null-safe plain price");
            string longLine = RecipeBenchFormat.OrderLine("Reaction: " + new string('x', 120));
            Check.Equal(RecipeBenchFormat.OrderLineMaxChars, longLine.Length, "order line clipped to 72");
            Check.True(longLine.EndsWith(RecipeBenchFormat.Ellipsis), "order line clipped with ellipsis");

            // feedback overload: order tag leads right after the item; no-order input = the exact 4-arg line
            Check.Equal(RecipeBenchFormat.MixedFeedback("House Elixir", "", "Flaming \u2192 Wired", 100),
                RecipeBenchFormat.MixedFeedback("House Elixir", "", "Flaming \u2192 Wired", 100, "", 0, 28), "feedback without order unchanged");
            Check.Equal("Mixed 1 \u00D7 Bourbon \u00B7 order +$6 \u00B7 $34.",
                RecipeBenchFormat.MixedFeedback("Bourbon", "", "Big Head", 100, "reaction", 6, 34), "feedback reaction tag");
            Check.Equal("Mixed 'Spur Special' \u00B7 clash -$3 \u00B7 $21.",
                RecipeBenchFormat.MixedFeedback("Bourbon", "Spur Special", "Heavy-Lidded", 100, "reaction_clash", -3, 21), "feedback clash tag");
            Check.Equal("Mixed 1 \u00D7 Bourbon \u00B7 order tie \u00B7 $28.",
                RecipeBenchFormat.MixedFeedback("Bourbon", "", "Big Head", 100, "dominant_tie", 0, 28), "feedback tie tag");
            Check.Equal("Mixed 1 \u00D7 Small-Batch Bourbon \u00B7 order +$6 \u00B7 $34.",
                RecipeBenchFormat.MixedFeedback("Small-Batch Bourbon", "", "Big Head", 100, "reaction", 6, 34), "long product name order feedback fits 48 exactly");
            Check.True(RecipeBenchFormat.MixedFeedback("Small-Batch Bourbon", "", "", 100, "reaction", 6, 34).Length <= 48, "order feedback clipped to 48");
        }

        private static void RecipeBench_Order_Predict_And_StartMix_RealCore()
        {
            WorldCatalog catalog = RecipeBenchOrderCatalog();
            BalanceConfig cfg = NewConfig();

            // O1 reaction: [chili_honey, hot_sauce] on Small-batch bourbon (baseValue 18, valueAdd 5 + 5, order +6 -> $34)
            RecipeBenchPrediction up = RecipeBenchActions.Predict(catalog, cfg, "bourbon", new List<string> { "chili_honey", "hot_sauce" });
            Check.True(up.valid, "reaction order valid: " + up.error);
            Check.Equal(34, up.price, "price incl. +$6 order bonus (18 + 10 + 6)");
            Check.Equal(10, up.valueAddTotal, "valueAddTotal is the plain sum (bonus separate)");
            Check.Equal(6, up.orderBonusValue, "orderBonusValue +6");
            Check.Equal("reaction", up.orderRuleId, "orderRuleId reaction");
            Check.Equal("Reaction: Chili Honey before Hot Sauce (+$6)", up.orderNote, "orderNote reaction copy");
            RecipeOrderView upView = RecipeBenchActions.OrderView(up);
            Check.True(upView.hasOrder && upView.hasNote && upView.hasBonus, "order view flags (reaction)");
            Check.Equal("Pour order: Reaction: Chili Honey before Hot Sauce (+$6)", upView.line, "order line");
            Check.Equal(RecipeBenchFormat.OrderToneReaction, upView.tone, "reaction tone");
            Check.Equal("Order bonus +$6", upView.bonusLine, "bonus line");
            Check.Equal("Price $34 (incl. +$6 order bonus)", upView.priceLine, "price line incl. order bonus");
            Check.Equal(28, upView.priceWithoutOrder, "price without the order delta (18 + 10)");

            // reversed order: the pair does not fire -> plain price, no note
            RecipeBenchPrediction down = RecipeBenchActions.Predict(catalog, cfg, "bourbon", new List<string> { "hot_sauce", "chili_honey" });
            Check.True(down.valid, "reversed order valid: " + down.error);
            Check.Equal(28, down.price, "reversed price (no bonus)");
            Check.Equal(0, down.orderBonusValue, "reversed orderBonusValue 0");
            Check.Equal("", down.orderRuleId, "reversed orderRuleId empty");
            Check.Equal("", down.orderNote, "reversed orderNote empty");
            RecipeOrderView downView = RecipeBenchActions.OrderView(down);
            Check.False(downView.hasOrder, "reversed view hasOrder false");
            Check.Equal("", downView.line, "reversed line empty");
            Check.Equal("Price $28", downView.priceLine, "reversed price line plain");

            // O1 clash: [copper_sulfate, flu_medicine] -> -$3 (18 + 2 + 4 - 3 = 21); reversed 24
            RecipeBenchPrediction clash = RecipeBenchActions.Predict(catalog, cfg, "bourbon", new List<string> { "copper_sulfate", "flu_medicine" });
            Check.True(clash.valid, "clash order valid: " + clash.error);
            Check.Equal(21, clash.price, "clash price (18 + 6 - 3)");
            Check.Equal(-3, clash.orderBonusValue, "clash orderBonusValue -3");
            Check.Equal("reaction_clash", clash.orderRuleId, "clash rule id");
            Check.Equal("Clash: Copper Sulfate before Flu Medicine (-$3)", clash.orderNote, "clash note copy");
            RecipeOrderView clashView = RecipeBenchActions.OrderView(clash);
            Check.Equal(RecipeBenchFormat.OrderToneClash, clashView.tone, "clash tone");
            Check.Equal("Pour order: Clash: Copper Sulfate before Flu Medicine (-$3)", clashView.line, "clash order line");
            Check.Equal("Order clash -$3", clashView.bonusLine, "clash bonus line");
            Check.Equal("Price $21 (incl. -$3 order clash)", clashView.priceLine, "clash price line");
            Check.Equal(24, clashView.priceWithoutOrder, "clash price without order");
            RecipeBenchPrediction clashRev = RecipeBenchActions.Predict(catalog, cfg, "bourbon", new List<string> { "flu_medicine", "copper_sulfate" });
            Check.Equal(24, clashRev.price, "reversed clash price 24 (no penalty)");
            Check.Equal("", clashRev.orderNote, "reversed clash note empty");

            // O2 dominant tie: [mint_shiver, ember_root] (both potency 50) -> first added dominates, tie note, no bonus
            RecipeBenchPrediction tieA = RecipeBenchActions.Predict(catalog, cfg, "bourbon", new List<string> { "mint_shiver", "ember_root" });
            Check.True(tieA.valid, "tie order valid: " + tieA.error);
            Check.Equal("frosty", tieA.dominantEffectId, "tie A: first added Mint Shiver dominates -> frosty");
            Check.Equal("Frosty", tieA.dominantEffectLabel, "tie A effect label Frosty");
            Check.Equal(0, tieA.orderBonusValue, "tie A: no bonus");
            Check.Equal("dominant_tie", tieA.orderRuleId, "tie A rule id");
            Check.Equal("Tie: Mint Shiver added first sets the dominant effect", tieA.orderNote, "tie A note copy");
            Check.Equal(25, tieA.price, "tie A price (18 + 3 + 4)");
            RecipeOrderView tieView = RecipeBenchActions.OrderView(tieA);
            Check.Equal(RecipeBenchFormat.OrderToneTie, tieView.tone, "tie tone");
            Check.Equal("Pour order: Tie: Mint Shiver added first sets the dominant effect", tieView.line, "tie order line");
            Check.False(tieView.hasBonus, "tie: no bonus");
            Check.Equal("", tieView.bonusLine, "tie: no bonus line");
            Check.Equal("Price $25", tieView.priceLine, "tie: plain price line");
            RecipeBenchPrediction tieB = RecipeBenchActions.Predict(catalog, cfg, "bourbon", new List<string> { "ember_root", "mint_shiver" });
            Check.Equal("fiery", tieB.dominantEffectId, "tie B: first added Ember Root dominates -> fiery");
            Check.Equal("Fiery", tieB.dominantEffectLabel, "tie B effect label Fiery");
            Check.Equal("Tie: Ember Root added first sets the dominant effect", tieB.orderNote, "tie B note copy");

            // double reaction: [mint_shiver, blue_lotus, cloud_berry] = +5 + 5 = +$10 -> 18 + 13 + 10 = 41
            RecipeBenchPrediction chain = RecipeBenchActions.Predict(catalog, cfg, "bourbon", new List<string> { "mint_shiver", "blue_lotus", "cloud_berry" });
            Check.True(chain.valid, "chain order valid: " + chain.error);
            Check.Equal(10, chain.orderBonusValue, "chain orderBonusValue +10");
            Check.Equal(41, chain.price, "chain price 41 (18 + 13 + 10)");
            Check.Equal("Reaction: Mint Shiver before Blue Lotus (+$5); Reaction: Blue Lotus before Cloud Berry (+$5)", chain.orderNote, "chain note joins both reactions");
            Check.Equal("reaction", chain.orderRuleId, "chain rule id reaction");
            RecipeOrderView chainView = RecipeBenchActions.OrderView(chain);
            Check.Equal(RecipeBenchFormat.OrderToneReaction, chainView.tone, "chain tone reaction");
            Check.Equal("Price $41 (incl. +$10 order bonus)", chainView.priceLine, "chain price line");
            Check.True(chainView.line.Length <= RecipeBenchFormat.OrderLineMaxChars, "long two-reaction note clipped to 72");

            // StartMix: the success feedback carries the order tag; the stored bottle keeps the pour order
            GameManager gm = new GameManager(cfg, catalog);
            gm.NewGame();
            SetInstance(gm);
            Check.True(gm.AddIngredient("chili_honey", 1).success && gm.AddIngredient("hot_sauce", 1).success, "fixture stock reaction pair");
            RecipeBenchSession s = new RecipeBenchSession();
            s.Open();
            s.SetBase("bourbon");
            s.SetMixIn(1, "chili_honey");
            s.SetMixIn(2, "hot_sauce");
            string fb;
            MixResult mix = RecipeBenchActions.StartMix(gm, s, out fb);
            Check.True(mix != null, "StartMix order reaction ok: " + fb);
            Check.Equal(6, mix.orderBonusValue, "StartMix mix.orderBonusValue 6");
            Check.Equal("Mixed 1 \u00D7 Small-batch bourbon \u00B7 order +$6 \u00B7 $34.", fb, "StartMix feedback carries the order tag + price");
            Check.True(fb.Length <= 48, "order feedback <= 48 (" + fb.Length + ")");
            List<BottleStock> bottles = BenchBottles(gm);
            Check.Equal(1, bottles.Count, "one bottle carried");
            if (bottles.Count == 1) Check.Seq(new[] { "chili_honey", "hot_sauce" }, bottles[0].ingredientIds, "bottle keeps the pour order");

            // clash feedback
            Check.True(gm.AddIngredient("copper_sulfate", 1).success && gm.AddIngredient("flu_medicine", 1).success, "fixture stock clash pair");
            RecipeBenchSession c = new RecipeBenchSession();
            c.Open();
            c.SetBase("bourbon");
            c.SetMixIn(1, "copper_sulfate");
            c.SetMixIn(2, "flu_medicine");
            MixResult cm = RecipeBenchActions.StartMix(gm, c, out fb);
            Check.True(cm != null, "StartMix clash ok: " + fb);
            Check.Equal(-3, cm.orderBonusValue, "StartMix clash bonus -3");
            Check.Equal("Mixed 1 \u00D7 Small-batch bourbon \u00B7 clash -$3 \u00B7 $21.", fb, "StartMix clash feedback");

            // tie-only feedback
            Check.True(gm.AddIngredient("mint_shiver", 1).success && gm.AddIngredient("ember_root", 1).success, "fixture stock tie pair");
            RecipeBenchSession t = new RecipeBenchSession();
            t.Open();
            t.SetBase("bourbon");
            t.SetMixIn(1, "mint_shiver");
            t.SetMixIn(2, "ember_root");
            MixResult tm = RecipeBenchActions.StartMix(gm, t, out fb);
            Check.True(tm != null, "StartMix tie ok: " + fb);
            Check.Equal(0, tm.orderBonusValue, "StartMix tie bonus 0");
            Check.Equal("dominant_tie", tm.orderRuleId, "StartMix tie rule id");
            Check.Equal("Mixed 1 \u00D7 Small-batch bourbon \u00B7 order tie \u00B7 $25.", fb, "StartMix tie feedback");

            // reversed order -> the unchanged no-order feedback line
            Check.True(gm.AddIngredient("hot_sauce", 1).success && gm.AddIngredient("chili_honey", 1).success, "fixture stock reversed pair");
            RecipeBenchSession r = new RecipeBenchSession();
            r.Open();
            r.SetBase("bourbon");
            r.SetMixIn(1, "hot_sauce");
            r.SetMixIn(2, "chili_honey");
            MixResult rm = RecipeBenchActions.StartMix(gm, r, out fb);
            Check.True(rm != null, "StartMix reversed ok: " + fb);
            Check.Equal(0, rm.orderBonusValue, "reversed: no order bonus");
            Check.True(fb.StartsWith("Mixed 1 \u00D7 Small-batch bourbon \u2014 "), "reversed feedback is the regular no-order line: " + fb);

            // invalid / null prediction -> empty order view
            RecipeOrderView none = RecipeBenchActions.OrderView(new RecipeBenchPrediction());
            Check.False(none.hasOrder, "invalid prediction -> hasOrder false");
            Check.Equal("", none.priceLine, "invalid prediction -> empty price line");
            Check.False(RecipeBenchActions.OrderView(null).hasOrder, "null prediction view null-safe");
        }

        // ------------------------------------------------------------------ 14. source guards

        private static void RecipeBench_Static_SourceGuards()
        {
            string formatSrc = ReadSource("Gameplay/Economy/RecipeBenchFormat.cs");
            string actionsSrc = ReadSource("Gameplay/Economy/RecipeBenchActions.cs");
            string uiSrc = ReadSource("UI/RecipeBenchUI.cs");
            string benchSrc = ReadSource("Gameplay/Interactables/Leap2/LabBenchInteractable.cs");

            // formatter: pure BCL (no UnityEngine, no Core), case-matched usings
            string[] allowedUsings = { "using System;", "using System.Collections.Generic;", "using System.Globalization;", "using System.Text;" };
            string[] fmtLines = formatSrc.Split('\n');
            for (int i = 0; i < fmtLines.Length; i++)
            {
                string line = fmtLines[i].Trim();
                if (!line.StartsWith("using ")) continue;
                Check.True(Array.IndexOf(allowedUsings, line) >= 0, "RecipeBenchFormat only uses BCL usings: " + line);
            }
            Check.False(CodeOnly(formatSrc).Contains("UnityEngine"), "RecipeBenchFormat has no UnityEngine");
            Check.False(CodeOnly(formatSrc).Contains("Underlord.Core"), "RecipeBenchFormat has no Core dependency");
            Check.False(formatSrc.Contains("System.Random") || formatSrc.Contains("DateTime") || formatSrc.Contains("Guid"), "RecipeBenchFormat has no dice/clocks");

            // actions: engine-free, reads Core rules, mutates only through public GameManager verbs
            Check.False(CodeOnly(actionsSrc).Contains("UnityEngine"), "RecipeBenchActions has no UnityEngine");
            Check.True(actionsSrc.Contains("MixCalculator.Evaluate("), "actions predict via MixCalculator.Evaluate");
            Check.True(actionsSrc.Contains("gm.TryConsumeIngredient("), "actions consume via GameManager.TryConsumeIngredient");
            Check.True(actionsSrc.Contains("gm.AddBottle("), "actions store via GameManager.AddBottle");
            Check.True(actionsSrc.Contains("gm.TryAddIngredient("), "actions refund via GameManager.TryAddIngredient");
            Check.True(actionsSrc.Contains("BottleStocks.AdditionalSlotsNeeded("), "hotbar room uses BottleStocks.AdditionalSlotsNeeded");
            Check.True(actionsSrc.Contains("cfg.mutationChainMinPurity") && actionsSrc.Contains("cfg.shakeQualityHigh"), "gate probe reads BalanceConfig purity/gate tunables");
            Check.False(actionsSrc.Contains("System.Random") || actionsSrc.Contains("DateTime") || actionsSrc.Contains("Guid"), "actions have no dice/clocks");
            string actionsCode = CodeOnly(actionsSrc);
            Check.False(actionsCode.Contains("player.bottles.Add(") || actionsCode.Contains("player.ingredients.Add(") || actionsCode.Contains("player.bottles =") || actionsCode.Contains("player.ingredients ="), "actions never write Core lists directly (snapshot DTO lists are fine)");

            // UI: runtime uGUI, IScreen LiveOverlay, no state writes, reflection hook signature
            Check.True(uiSrc.Contains("public sealed class RecipeBenchUI : MonoBehaviour, IScreen"), "RecipeBenchUI implements IScreen");
            Check.True(uiSrc.Contains("RuntimeScreenId = \"recipe_bench\""), "runtime screen id constant recipe_bench");
            Check.True(uiSrc.Contains("public string ScreenId"), "IScreen.ScreenId implemented");
            Check.True(uiSrc.Contains("UILayer.LiveOverlay"), "Layer LiveOverlay");
            Check.True(uiSrc.Contains("public bool PausesTime { get { return false; } }"), "PausesTime false (timeScale stays 1.0)");
            Check.True(uiSrc.Contains("public bool IsVisible { get { return IsOpen; } }"), "IsVisible mirrors IsOpen");
            Check.True(uiSrc.Contains("public static RecipeBenchUI Instance"), "static Instance");
            Check.True(uiSrc.Contains("public static Action OnClosed"), "static OnClosed");
            Check.True(uiSrc.Contains("public bool OpenForLab(GameManager gm)"), "OpenForLab(gm)");
            Check.True(uiSrc.Contains("public bool OpenForBench(LabBenchInteractable bench)"), "OpenForBench(bench) reflection target");
            Check.True(uiSrc.Contains("public void Confirm()"), "Confirm() Start Mix");
            Check.True(uiSrc.Contains("RecipeBenchActions.StartMix("), "Confirm calls RecipeBenchActions.StartMix");
            Check.True(uiSrc.Contains("UIScreenStack.Register(this)") && uiSrc.Contains("UIScreenStack.Unregister(this)"), "registers with UIScreenStack");
            Check.True(uiSrc.Contains("UiKit.Round16()") && uiSrc.Contains("UiKit.Round8()") && uiSrc.Contains("UiKit.Outline16()") && uiSrc.Contains("UiKit.Pill()"), "uses the UiKit sprite kit");
            Check.True(uiSrc.Contains("AddComponent<InputField>()"), "legacy InputField used for the batch name");
            Check.True(uiSrc.Contains("RecipeBenchFormat.BatchNameHint"), "placeholder uses BatchNameHint");
            // order-sensitive mixing surfaced in the bench (Ada/user follow-up): hint line under the slots + note + price line
            Check.True(uiSrc.Contains("RecipeBenchFormat.OrderHint"), "bench shows the pour-order hint line (RB_OrderHint)");
            Check.True(uiSrc.Contains("\"RB_OrderLine\""), "right pane has the pour-order note line RB_OrderLine");
            Check.True(uiSrc.Contains("\"RB_PriceLine\""), "right pane has the price line RB_PriceLine");
            Check.True(uiSrc.Contains("RecipeBenchActions.OrderView(prediction)"), "UI builds the order view from the prediction");
            Check.True(uiSrc.Contains("RecipeBenchFormat.OrderToneClash") && uiSrc.Contains("RecipeBenchFormat.OrderToneReaction"), "order line coloured by tone (clash red / reaction amber)");
            Check.True(actionsSrc.Contains("p.orderBonusValue = mix.orderBonusValue") && actionsSrc.Contains("p.orderRuleId = mix.orderRuleId") && actionsSrc.Contains("p.orderNote = mix.orderNote"), "Predict carries Core's order fields");
            Check.True(actionsSrc.Contains("public static RecipeOrderView OrderView(RecipeBenchPrediction prediction)"), "RecipeBenchActions.OrderView(prediction)");
            Check.True(actionsSrc.Contains("mix.orderRuleId") && actionsSrc.Contains("mix.orderBonusValue"), "StartMix feedback uses the real MixResult order fields");
            Check.True(formatSrc.Contains("public sealed class RecipeOrderView"), "pure RecipeOrderView view-model");
            Check.True(formatSrc.Contains("public const string OrderHint") && formatSrc.Contains("public const string OrderLinePrefix"), "order copy constants in RecipeBenchFormat");
            Check.True(uiSrc.Contains("IPointerClickHandler"), "mouse clicks via EventSystem pointer handler");
            Check.True(uiSrc.Contains("IconSprites.Get("), "icons through IconSprites.Get");
            Check.True(uiSrc.Contains("public static string[] IconCandidates") || formatSrc.Contains("public static string[] IconCandidates"), "icon candidates in the formatter");
            Check.True(uiSrc.Contains("ENABLE_LEGACY_INPUT_MANAGER"), "legacy Input guarded");
            Check.True(uiSrc.Contains("RecipeBenchFormat.KeyAction("), "keys routed through the pure KeyAction map");
            Check.True(uiSrc.Contains("GameEvents.OnStateReplaced") && uiSrc.Contains("GameEvents.OnBottlesChanged") && uiSrc.Contains("GameEvents.OnIngredientsChanged"), "subscribes to state / bottle / ingredient events");
            Check.False(CodeOnly(uiSrc).Contains("dirtyCash =") || CodeOnly(uiSrc).Contains(".bottles.Add(") || CodeOnly(uiSrc).Contains(".ingredients.Add("), "UI never mutates Core state directly");
            Check.False(CodeOnly(uiSrc).Contains("MinigameDirector.TryBegin"), "UI does not drive the minigame director (bench mixes directly via Core verbs)");

            // LabBenchInteractable hook is additive + duck-typed
            Check.True(benchSrc.Contains("openScreenOnInteract"), "LabBenchInteractable has openScreenOnInteract flag");
            Check.True(benchSrc.Contains("Underlord.UI.RecipeBenchUI"), "resolves RecipeBenchUI by full type name");
            Check.True(benchSrc.Contains("OpenForBench"), "calls OpenForBench by reflection");
            Check.True(benchSrc.Contains("TryOpenRecipeBench()"), "Interact calls TryOpenRecipeBench");
            Check.True(benchSrc.Contains("manager.TryUpgradeLab(siteId)"), "legacy lab upgrade intact");
            Check.False(CodeOnly(benchSrc).Contains("using Underlord.UI"), "UL.Gameplay still does not reference UL.UI");
            Check.False(CodeOnly(benchSrc).Contains("RecipeBenchUI screen"), "no compile-time UL.UI field in LabBenchInteractable");
        }
    }
}
