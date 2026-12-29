using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Underlord.UI
{
    /// <summary>Logical actions of the mixing / recipe bench screen (RecipeBenchFormat.KeyAction maps key names to these).</summary>
    public enum RecipeBenchKey
    {
        None = 0,
        Up = 1,
        Down = 2,
        Left = 3,
        Right = 4,
        Remove = 5,
        Name = 6,
        Start = 7,
        Close = 8
    }

    /// <summary>One entry of the bench's catalog snapshot (product, mix-in ingredient or predicted effect).</summary>
    public sealed class RecipeChoice
    {
        /// <summary>Core id (productId / ingredientId / effectId); "" = none.</summary>
        public string id = "";
        public string displayName = "";
        /// <summary>Primary icon id for IconSprites.Get (see IconCandidates) — "" when unknown.</summary>
        public string iconId = "";
        /// <summary>2-4 letter text glyph fallback when the icon sprite is missing ("" when empty).</summary>
        public string glyph = "";
        /// <summary>Ingredient effect id ("" for products / effectless ingredients such as seed_clone).</summary>
        public string effectId = "";
        public int potency = 0;
        public int valueAdd = 0;

        public bool Exists { get { return !string.IsNullOrEmpty(id); } }
    }

    /// <summary>
    /// Plain catalog snapshot the bench formatter works on (built from Core's WorldCatalog by
    /// RecipeBenchActions.Snapshot). Pure data: no Core types in this file.
    /// </summary>
    public sealed class RecipeBenchCatalog
    {
        public List<RecipeChoice> products = new List<RecipeChoice>();
        public List<RecipeChoice> ingredients = new List<RecipeChoice>();
        public Dictionary<string, string> effectDisplayNames = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>Product choice by id, or null (null/empty id safe).</summary>
        public RecipeChoice FindProduct(string id)
        {
            return Find(products, id);
        }

        /// <summary>Ingredient choice by id, or null (null/empty id safe).</summary>
        public RecipeChoice FindIngredient(string id)
        {
            return Find(ingredients, id);
        }

        /// <summary>Display name of an effect id ("flaming" -> "Flaming"); unknown ids return the id itself, "" / null -> "".</summary>
        public string EffectLabel(string effectId)
        {
            string id = (effectId ?? "").Trim();
            if (id.Length == 0) return "";
            string name;
            if (effectDisplayNames != null && effectDisplayNames.TryGetValue(id, out name) && !string.IsNullOrEmpty(name)) return name;
            return id;
        }

        /// <summary>Ids of the products in catalog order (for cycling / tests).</summary>
        public List<string> ProductIds()
        {
            return Ids(products);
        }

        /// <summary>Ids of the ingredients in catalog order (for cycling / tests).</summary>
        public List<string> IngredientIds()
        {
            return Ids(ingredients);
        }

        private static RecipeChoice Find(List<RecipeChoice> list, string id)
        {
            if (list == null) return null;
            string key = (id ?? "").Trim();
            if (key.Length == 0) return null;
            for (int i = 0; i < list.Count; i++)
            {
                RecipeChoice c = list[i];
                if (c != null && c.id == key) return c;
            }
            return null;
        }

        private static List<string> Ids(List<RecipeChoice> list)
        {
            List<string> ids = new List<string>();
            if (list == null) return ids;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && !string.IsNullOrEmpty(list[i].id)) ids.Add(list[i].id);
            }
            return ids;
        }
    }

    /// <summary>One of the four input cells (slot 0 = Base Product, slots 1..3 = Mix-ins).</summary>
    public sealed class RecipeSlotView
    {
        public int index;
        public bool isBase;
        public bool empty = true;
        /// <summary>Full item label: display name, or "Pick a base product" / "+ Add mix-in" when empty.</summary>
        public string label = "";
        /// <summary>Compact label for the 96 x 96 cell (display name clipped to 10 chars, "BASE" / "+").</summary>
        public string shortLabel = "";
        /// <summary>Icon id for IconSprites.Get ("" when empty; see RecipeBenchFormat.IconCandidates).</summary>
        public string iconId = "";
        /// <summary>Text glyph shown when the icon sprite is missing ("+" on an empty mix-in cell).</summary>
        public string glyph = "+";
        /// <summary>Chosen item id: product id in slot 0, ingredient id in slots 1..3 ("" when empty).</summary>
        public string itemId = "";
        /// <summary>Chosen ingredient id in slots 1..3 ("" in slot 0 or when empty).</summary>
        public string ingredientId = "";
        /// <summary>Cell role label: "BASE PRODUCT" / "MIX-IN 1" .. "MIX-IN 3".</summary>
        public string roleLabel = "";
    }

    /// <summary>One row of the right-hand Effect Preview list (dominant effect first, then mutation chain steps).</summary>
    public sealed class RecipePreviewLine
    {
        public int index;
        public string effectId = "";
        public string iconId = "";
        public string glyph = "";
        public string label = "";
        /// <summary>ToneDominant ("dominant") for the first line, ToneMutation ("mutation") for chain steps.</summary>
        public string tone = "";
    }

    /// <summary>
    /// Pour-order block of the bench right pane (Core's order-sensitive mixing: MixResult.orderNote /
    /// orderRuleId / orderBonusValue, built by RecipeBenchFormat.OrderView). Pure data; no Core types.
    /// </summary>
    public sealed class RecipeOrderView
    {
        /// <summary>True when any order rule / note / bonus applied (false = regular order-neutral batch).</summary>
        public bool hasOrder;
        /// <summary>Core orderRuleId ("" | "reaction" | "reaction_clash" | "dominant_tie", comma-joined).</summary>
        public string orderRuleId = "";
        /// <summary>Core orderBonusValue: reaction sum (+ bonus, - clash, 0 none).</summary>
        public int bonus;
        /// <summary>Predicted price INCLUDING the order delta (MixCalculator price at the bench quality).</summary>
        public int price;
        /// <summary>Predicted price without the order delta (price - bonus, clamped >= 0).</summary>
        public int priceWithoutOrder;
        /// <summary>OrderToneReaction / OrderToneClash / OrderToneTie / "" (see RecipeBenchFormat.OrderTone).</summary>
        public string tone = "";
        /// <summary>"Pour order: Reaction: Chili Honey before Hot Sauce (+$6)" (clipped to OrderLineMaxChars) or "" when no note.</summary>
        public string line = "";
        /// <summary>"Order bonus +$6" / "Order clash -$3"; "" when bonus == 0.</summary>
        public string bonusLine = "";
        /// <summary>"Price $34 (incl. +$6 order bonus)" / "Price $22 (incl. -$4 order clash)" / "Price $28"; "" when price <= 0 and no bonus.</summary>
        public string priceLine = "";
        public bool hasNote { get { return !string.IsNullOrEmpty(line); } }
        public bool hasBonus { get { return bonus != 0; } }
    }

    /// <summary>
    /// Pure, engine-free copy + view-model builders for the Phase 2 Mixing / Recipe Bench screen
    /// (base product + 1..3 mix-ins, predicted effects / mutation chain, batch name, Start Mix).
    /// No UnityEngine and no Core types (like ContainerScreenFormat): Core reads (catalog snapshot,
    /// MixCalculator prediction, ingredient stock, validation, the mix itself) live in
    /// RecipeBenchActions; this file owns every label, view-model, refusal and feedback string so
    /// they are deterministic and testable offline.
    ///
    /// Row strings are clipped to RowMaxChars (48); the keycap hint is at most HintMaxChars (80)
    /// and the typing hint at most 48 (the keycap hint is the 82-char line from the Phase 2 spec).
    ///
    /// Icons: the shipped icon manifest (docs/art/ui/svg/icons.json, 121 ids, flat
    /// "ui_icon_&lt;id&gt;.png" files) uses the bare effect / ingredient / product id — there are
    /// no "effect_" / "product_" prefixed sprite ids in the manifest, so IconCandidates returns
    /// the id (and a small alias for the 3 catalog entries that differ: legend_green -> legend,
    /// neon_glow -> neon, seed_clone -> seed). The UI falls back to the text glyph when
    /// IconSprites.Has is false for every candidate.
    /// </summary>
    public static class RecipeBenchFormat
    {
        // ------------------------------------------------------------------ structure

        /// <summary>Input cells on the bench: slot 0 base product + 3 mix-in slots.</summary>
        public const int SlotCount = 4;
        public const int BaseSlotIndex = 0;
        public const int MaxMixIns = 3;
        public const int MaxPreviewLines = 8;

        // ------------------------------------------------------------------ copy / limits

        public const int RowMaxChars = 48;
        public const int FeedbackMaxChars = 48;
        public const int HintMaxChars = 82;
        public const int NameMaxChars = 24;
        public const int ShortLabelMaxChars = 10;

        public const string ScreenTitle = "MIXING BENCH";
        public const string PanelName = "RECIPE_BENCH_Panel";
        public const string Ellipsis = "\u2026";
        public const string Dot = " \u00B7 ";
        public const string Arrow = " \u2192 ";

        public const string InputsHeading = "INPUT SLOTS";
        public const string PreviewHeading = "EFFECT PREVIEW";
        public const string ChainHeading = "MUTATION CHAIN";
        public const string StockHeading = "STASH CHECK";
        public const string NameHeading = "BATCH NAME";

        public const string StartLabel = "Start Mix [Enter]";
        public const string PrevLabel = "\u25C0 [A]";
        public const string NextLabel = "[D] \u25B6";
        public const string RemoveLabel = "[X] Remove";

        public const string Hint = "[W/S] slot \u00B7 [A/D] cycle \u00B7 [X] remove \u00B7 [N] name \u00B7 [Enter] Start Mix \u00B7 [Esc] close";
        public const string TypingHint = "Type a batch name \u00B7 [Enter] save \u00B7 [Esc] cancel";

        public const string ToneDominant = "dominant";
        public const string ToneMutation = "mutation";

        public const string BaseRoleLabel = "BASE PRODUCT";
        public const string MixInRolePrefix = "MIX-IN ";

        public const string EmptyBaseLabel = "Pick a base product";
        public const string EmptyMixInLabel = "+ Add mix-in";

        public const string NoRunActive = "No run active.";
        public const string PickBase = "Pick a base product.";
        public const string AddMixIn = "Add at least 1 mix-in.";
        public const string HotbarFull = "Hotbar full \u2014 no room for the batch.";
        public const string InvalidRecipe = "Can't mix that recipe.";
        public const string BaseStays = "Slot 0 is the base product.";
        public const string NothingToRemove = "Nothing to remove.";
        public const string NoMutationLine = "No mutation \u2014 single effect";
        public const string MutationChainPrefix = "Mutation chain: ";
        public const string UsesNothing = "Uses: nothing yet";
        public const string PreviewEmpty = "Pick base + mix-ins to preview effects.";
        public const string NoEffectLine = "No effect from these mix-ins.";
        public const string BatchNameHint = "Batch name (optional) \u2014 e.g. 'Spur Special'";
        public const string UnnamedBatch = "Unnamed batch";
        public const string PreviewNotePrefix = "Effect preview at Q";
        public const string LockedStepSuffix = " \u2014 step 2 needs Q";
        public const string StockPrefix = "Ingredients in stock: ";
        public const string UsesPrefix = "Uses ";
        public const string MixedPrefix = "Mixed ";
        public const string BatchPrefix = "Batch: ";

        // ---- pour order (order-sensitive mixing: MixResult.orderNote / orderRuleId / orderBonusValue)
        /// <summary>Budget of the pour-order note / price lines (wider right-pane rows, 860 px).</summary>
        public const int OrderLineMaxChars = 72;
        /// <summary>Label in front of Core's orderNote in the right pane: "Pour order: Reaction: … (+$6)".</summary>
        public const string OrderLinePrefix = "Pour order: ";
        /// <summary>Small line under the input slots telling players that pour order matters (56 chars).</summary>
        public const string OrderHint = "Pour order matters \u2014 some pairs react (+$) or clash (\u2212$)";
        /// <summary>Tone tokens of a pour-order result (RecipeOrderView.tone -> line colour).</summary>
        public const string OrderToneReaction = "reaction";
        public const string OrderToneClash = "clash";
        public const string OrderToneTie = "tie";
        /// <summary>Price line prefix: "Price $34 (incl. +$6 order bonus)".</summary>
        public const string PricePrefix = "Price $";
        /// <summary>Feedback order tag: "order +$6" / "clash -$3" / "order tie".</summary>
        public const string OrderTagPrefix = "order ";
        public const string OrderClashTagPrefix = "clash -$";

        // ------------------------------------------------------------------ names / glyphs / icons

        /// <summary>Role label of a slot: "BASE PRODUCT" for index 0, "MIX-IN n" for 1..3 ("" out of range).</summary>
        public static string RoleLabel(int index)
        {
            if (index == BaseSlotIndex) return BaseRoleLabel;
            if (index < 1 || index > MaxMixIns) return "";
            return MixInRolePrefix + index.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Compact label for a 96 x 96 cell: display name clipped to 10 chars ("House Elixir" -> "House Elix…").</summary>
        public static string ShortLabel(string displayName)
        {
            string s = (displayName ?? "").Trim();
            if (s.Length == 0) return "";
            return Clip(s, ShortLabelMaxChars);
        }

        /// <summary>2-4 letter uppercase glyph from a display name (letters + digits only; "House Elixir" -> "HOU", "Pick a base product" not used) — "?" when nothing usable.</summary>
        public static string Glyph(string displayName, string id)
        {
            string source = (displayName ?? "").Trim();
            if (source.Length == 0) source = (id ?? "").Trim();
            if (source.Length == 0) return "?";
            StringBuilder sb = new StringBuilder(3);
            for (int i = 0; i < source.Length && sb.Length < 3; i++)
            {
                char c = source[i];
                if (char.IsLetterOrDigit(c)) sb.Append(char.ToUpperInvariant(c));
            }
            return sb.Length == 0 ? "?" : sb.ToString();
        }

        /// <summary>
        /// Icon-manifest alias for a catalog id: the 3 seeded ids whose sprite differs from their
        /// Core id (legend_green -> legend, neon_glow -> neon, seed_clone -> seed); every other id
        /// is returned trimmed as-is. Never returns null.
        /// </summary>
        public static string IconAlias(string id)
        {
            string key = (id ?? "").Trim();
            if (key.Length == 0) return "";
            switch (key)
            {
                case "legend_green": return "legend";
                case "neon_glow": return "neon";
                case "seed_clone": return "seed";
                default: return key;
            }
        }

        /// <summary>Icon ids to try with IconSprites.Has/Get in order: alias first when it differs, then the raw id. Empty array for "" / null.</summary>
        public static string[] IconCandidates(string id)
        {
            string key = (id ?? "").Trim();
            if (key.Length == 0) return new string[0];
            string alias = IconAlias(key);
            if (alias.Length > 0 && alias != key) return new string[] { alias, key };
            return new string[] { key };
        }

        /// <summary>Cleans a batch name while typing: control chars become spaces, runs of spaces collapse to one, clipped to NameMaxChars (no trim).</summary>
        public static string CleanBatchName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            StringBuilder sb = new StringBuilder(Math.Min(name.Length, NameMaxChars));
            bool lastSpace = false;
            for (int i = 0; i < name.Length && sb.Length < NameMaxChars; i++)
            {
                char c = name[i];
                if (c < 32 || c == 127) c = ' ';
                if (c == ' ')
                {
                    if (lastSpace) continue;
                    lastSpace = true;
                }
                else
                {
                    lastSpace = false;
                }
                sb.Append(c);
            }
            return sb.ToString();
        }

        /// <summary>Final batch name: CleanBatchName + trim (empty when nothing usable).</summary>
        public static string SanitizeBatchName(string name)
        {
            return CleanBatchName(name).Trim();
        }

        /// <summary>"Batch: Spur Special" / "Unnamed batch".</summary>
        public static string BatchLine(string batchName)
        {
            string name = SanitizeBatchName(batchName);
            return name.Length == 0 ? UnnamedBatch : BatchPrefix + name;
        }

        // ------------------------------------------------------------------ slot views

        /// <summary>
        /// Builds the 4 slot view-models: slot 0 from the base product id, slots 1..3 from the
        /// mix-in ids (index 0..2, "" = empty). Ids that are empty or not in the snapshot render as
        /// empty cells (the raw id is kept in itemId / ingredientId for callers / tests). Null-safe.
        /// </summary>
        public static List<RecipeSlotView> BuildSlots(RecipeBenchCatalog catalog, string baseProductId, IList<string> mixIns)
        {
            List<RecipeSlotView> views = new List<RecipeSlotView>(SlotCount);
            for (int i = 0; i < SlotCount; i++)
            {
                RecipeSlotView view = new RecipeSlotView();
                view.index = i;
                view.isBase = i == BaseSlotIndex;
                view.roleLabel = RoleLabel(i);
                string id = i == BaseSlotIndex
                    ? (baseProductId ?? "").Trim()
                    : (mixIns != null && i - 1 < mixIns.Count ? (mixIns[i - 1] ?? "").Trim() : "");
                RecipeChoice choice = catalog == null || id.Length == 0
                    ? null
                    : (i == BaseSlotIndex ? catalog.FindProduct(id) : catalog.FindIngredient(id));
                if (choice == null)
                {
                    view.empty = true;
                    view.itemId = id;
                    view.ingredientId = i == BaseSlotIndex ? "" : id;
                    view.glyph = "+";
                    view.shortLabel = i == BaseSlotIndex ? "BASE" : "+";
                    view.label = i == BaseSlotIndex ? EmptyBaseLabel : EmptyMixInLabel;
                    view.iconId = "";
                }
                else
                {
                    view.empty = false;
                    view.itemId = choice.id;
                    view.ingredientId = i == BaseSlotIndex ? "" : choice.id;
                    view.iconId = string.IsNullOrEmpty(choice.iconId) ? IconAlias(choice.id) : choice.iconId;
                    view.glyph = string.IsNullOrEmpty(choice.glyph) ? Glyph(choice.displayName, choice.id) : choice.glyph;
                    view.label = string.IsNullOrEmpty(choice.displayName) ? choice.id : choice.displayName;
                    view.shortLabel = ShortLabel(view.label);
                }
                views.Add(view);
            }
            return views;
        }

        // ------------------------------------------------------------------ preview

        /// <summary>Effect ids in preview order from a prediction's dominant effect + mutation chain (empty ids skipped).</summary>
        public static List<string> PreviewEffectIds(string dominantEffectId, IList<string> chainEffectIds)
        {
            List<string> ids = new List<string>();
            string dominant = (dominantEffectId ?? "").Trim();
            if (dominant.Length > 0) ids.Add(dominant);
            if (chainEffectIds != null)
            {
                for (int i = 0; i < chainEffectIds.Count; i++)
                {
                    string id = (chainEffectIds[i] ?? "").Trim();
                    if (id.Length > 0) ids.Add(id);
                }
            }
            return ids;
        }

        /// <summary>
        /// Builds up to MaxPreviewLines (8) preview rows: the dominant effect first (tone
        /// "dominant"), then each mutation chain step (tone "mutation"). Consecutive duplicate
        /// effect ids collapse; empty ids are skipped. Null-safe.
        /// </summary>
        public static List<RecipePreviewLine> PreviewLines(RecipeBenchCatalog catalog, IList<string> effectIds)
        {
            List<RecipePreviewLine> lines = new List<RecipePreviewLine>();
            if (effectIds == null) return lines;
            string last = "";
            for (int i = 0; i < effectIds.Count && lines.Count < MaxPreviewLines; i++)
            {
                string id = (effectIds[i] ?? "").Trim();
                if (id.Length == 0 || id == last) continue;
                last = id;
                RecipePreviewLine line = new RecipePreviewLine();
                line.index = lines.Count;
                line.effectId = id;
                line.iconId = IconAlias(id);
                string label = catalog != null ? catalog.EffectLabel(id) : id;
                if (string.IsNullOrEmpty(label)) label = id;
                line.label = label;
                line.glyph = Glyph(label, id);
                line.tone = lines.Count == 0 ? ToneDominant : ToneMutation;
                lines.Add(line);
            }
            return lines;
        }

        private static List<string> ChainLabels(RecipeBenchCatalog catalog, string dominantEffectId, IList<string> chainEffectIds)
        {
            List<string> labels = new List<string>();
            string dominant = (dominantEffectId ?? "").Trim();
            if (dominant.Length > 0) labels.Add(Label(catalog, dominant));
            if (chainEffectIds != null)
            {
                for (int i = 0; i < chainEffectIds.Count; i++)
                {
                    string id = (chainEffectIds[i] ?? "").Trim();
                    if (id.Length > 0) labels.Add(Label(catalog, id));
                }
            }
            return labels;
        }

        private static string Label(RecipeBenchCatalog catalog, string effectId)
        {
            string label = catalog != null ? catalog.EffectLabel(effectId) : effectId;
            return string.IsNullOrEmpty(label) ? effectId : label;
        }

        /// <summary>"Mutation chain: Flaming → Wired" (dominant effect then each chain step); no chain -> "No mutation — single effect". Clipped to 48.</summary>
        public static string MutationsLine(RecipeBenchCatalog catalog, string dominantEffectId, IList<string> chainEffectIds)
        {
            List<string> labels = ChainLabels(catalog, dominantEffectId, chainEffectIds);
            if (labels.Count < 2) return NoMutationLine;
            StringBuilder sb = new StringBuilder(MutationChainPrefix);
            for (int i = 0; i < labels.Count; i++)
            {
                if (i > 0) sb.Append(Arrow);
                sb.Append(labels[i]);
            }
            return Clip(sb.ToString(), RowMaxChars);
        }

        /// <summary>Effect summary used in feedback: "Flaming → Wired" / "Flaming" / "" (no effect).</summary>
        public static string EffectSummary(RecipeBenchCatalog catalog, string dominantEffectId, IList<string> chainEffectIds)
        {
            List<string> labels = ChainLabels(catalog, dominantEffectId, chainEffectIds);
            if (labels.Count == 0) return "";
            return string.Join(Arrow, labels.ToArray());
        }

        /// <summary>"Effect preview at Q100" or "Effect preview at Q100 — step 2 needs Q110" (hasLockedStep = a chain step exists only above the purity gate).</summary>
        public static string PreviewNote(int qualityPercent, bool hasLockedStep, int gatePercent)
        {
            int q = qualityPercent < 0 ? 0 : qualityPercent;
            string text = PreviewNotePrefix + q.ToString(CultureInfo.InvariantCulture);
            if (hasLockedStep && gatePercent > q)
                text += LockedStepSuffix + gatePercent.ToString(CultureInfo.InvariantCulture);
            return Clip(text, RowMaxChars);
        }

        // ------------------------------------------------------------------ cost / stock lines

        /// <summary>
        /// "Uses 1 × Soda Pop · 1 × Chili Honey" (duplicates counted: "2 × Soda Pop"); "Uses: nothing
        /// yet" with no mix-ins. Refuses nothing; unknown ids render as their id. Clipped to 48.
        /// </summary>
        public static string UsesLine(RecipeBenchCatalog catalog, IList<string> ingredientIds)
        {
            if (ingredientIds == null) return UsesNothing;
            List<string> order = new List<string>();
            List<int> counts = new List<int>();
            for (int i = 0; i < ingredientIds.Count; i++)
            {
                string id = (ingredientIds[i] ?? "").Trim();
                if (id.Length == 0) continue;
                int index = order.IndexOf(id);
                if (index < 0)
                {
                    order.Add(id);
                    counts.Add(1);
                }
                else
                {
                    counts[index] = counts[index] + 1;
                }
            }
            if (order.Count == 0) return UsesNothing;
            StringBuilder sb = new StringBuilder(UsesPrefix);
            for (int i = 0; i < order.Count; i++)
            {
                if (i > 0) sb.Append(Dot);
                sb.Append(counts[i].ToString(CultureInfo.InvariantCulture));
                sb.Append(" \u00D7 ");
                RecipeChoice choice = catalog != null ? catalog.FindIngredient(order[i]) : null;
                string name = choice != null && !string.IsNullOrEmpty(choice.displayName) ? choice.displayName : order[i];
                sb.Append(name);
            }
            return Clip(sb.ToString(), RowMaxChars);
        }

        /// <summary>Purity-gate line: "Q110+ adds Anti-Gravity" (hidden / "" when no gate effect or label).</summary>
        public static string GateLine(int gatePercent, string gateEffectLabel)
        {
            string label = (gateEffectLabel ?? "").Trim();
            if (label.Length == 0) return "";
            int gp = gatePercent < 0 ? 0 : gatePercent;
            return Clip("Q" + gp.ToString(CultureInfo.InvariantCulture) + "+ adds " + label, RowMaxChars);
        }

        /// <summary>"Ingredients in stock: 2 / 2" (have / need; negatives clamp to 0).</summary>
        public static string StockLine(int have, int need)
        {
            int h = have < 0 ? 0 : have;
            int n = need < 0 ? 0 : need;
            return StockPrefix + h.ToString(CultureInfo.InvariantCulture) + " / " + n.ToString(CultureInfo.InvariantCulture);
        }

        // ------------------------------------------------------------------ pour order (MixResult order rules)

        /// <summary>
        /// Tone of a pour-order result: OrderToneClash (negative bonus or a "reaction_clash" rule),
        /// OrderToneReaction (positive bonus or a "reaction" rule), OrderToneTie (a note / rule with no
        /// value change, e.g. "dominant_tie"), "" when no order rule applied. ruleId tokens are
        /// comma-separated (Core: "reaction,dominant_tie"). Null-safe.
        /// </summary>
        public static string OrderTone(string orderRuleId, int orderBonusValue, string orderNote)
        {
            bool anyRule = HasOrderRule(orderRuleId, "reaction") || HasOrderRule(orderRuleId, "reaction_clash") || HasOrderRule(orderRuleId, "dominant_tie");
            bool anyNote = !string.IsNullOrEmpty((orderNote ?? "").Trim());
            if (!anyRule && !anyNote && orderBonusValue == 0) return "";
            if (orderBonusValue < 0 || HasOrderRule(orderRuleId, "reaction_clash")) return OrderToneClash;
            if (orderBonusValue > 0 || HasOrderRule(orderRuleId, "reaction")) return OrderToneReaction;
            return OrderToneTie;
        }

        private static bool HasOrderRule(string orderRuleId, string rule)
        {
            if (string.IsNullOrEmpty(orderRuleId)) return false;
            string[] parts = orderRuleId.Split(',');
            for (int i = 0; i < parts.Length; i++)
            {
                if (string.Equals((parts[i] ?? "").Trim(), rule, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        /// <summary>"Pour order: Reaction: Chili Honey before Hot Sauce (+$6)" (clipped to OrderLineMaxChars); "" when the note is empty.</summary>
        public static string OrderLine(string orderNote)
        {
            string note = (orderNote ?? "").Trim();
            if (note.Length == 0) return "";
            return Clip(OrderLinePrefix + note, OrderLineMaxChars);
        }

        /// <summary>"Order bonus +$6" / "Order clash -$3"; "" for 0.</summary>
        public static string OrderBonusLine(int orderBonusValue)
        {
            if (orderBonusValue == 0) return "";
            int abs = orderBonusValue < 0 ? -orderBonusValue : orderBonusValue;
            return (orderBonusValue > 0 ? "Order bonus +$" : "Order clash -$") + abs.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// "Price $34 (incl. +$6 order bonus)" / "Price $22 (incl. -$4 order clash)" / "Price $28" (no
        /// order delta); "" when price &lt;= 0 and bonus == 0. Clipped to OrderLineMaxChars.
        /// </summary>
        public static string PriceLine(int price, int orderBonusValue)
        {
            int p = price < 0 ? 0 : price;
            if (p == 0 && orderBonusValue == 0) return "";
            string text = PricePrefix + p.ToString(CultureInfo.InvariantCulture);
            if (orderBonusValue > 0)
                text += " (incl. +$" + orderBonusValue.ToString(CultureInfo.InvariantCulture) + " order bonus)";
            else if (orderBonusValue < 0)
            {
                int abs = -orderBonusValue;
                text += " (incl. -$" + abs.ToString(CultureInfo.InvariantCulture) + " order clash)";
            }
            return Clip(text, OrderLineMaxChars);
        }

        /// <summary>
        /// Full pour-order view-model for the bench right pane from Core's order fields + the predicted
        /// price (MixCalculator price already includes orderBonusValue). Null-safe: no note / rule /
        /// bonus -> hasOrder false, line/bonusLine "", priceLine "Price $N" (or "" when price is 0).
        /// </summary>
        public static RecipeOrderView OrderView(string orderNote, string orderRuleId, int orderBonusValue, int price)
        {
            RecipeOrderView v = new RecipeOrderView();
            v.orderRuleId = (orderRuleId ?? "").Trim();
            v.bonus = orderBonusValue;
            v.price = price < 0 ? 0 : price;
            v.tone = OrderTone(orderRuleId, orderBonusValue, orderNote);
            v.line = OrderLine(orderNote);
            v.bonusLine = OrderBonusLine(orderBonusValue);
            v.priceLine = PriceLine(v.price, orderBonusValue);
            int without = v.price - orderBonusValue;
            v.priceWithoutOrder = without < 0 ? 0 : without;
            v.hasOrder = v.tone.Length > 0 || v.bonus != 0 || v.line.Length > 0;
            return v;
        }

        // ------------------------------------------------------------------ refusals / feedback

        /// <summary>"No Soda Pop in stock." (clipped to 48).</summary>
        public static string NoStock(string ingredientName)
        {
            string name = (ingredientName ?? "").Trim();
            return Clip("No " + name + " in stock.", RowMaxChars);
        }

        /// <summary>"Need 2 × Soda Pop — 1 in stock." (clipped to 48).</summary>
        public static string ShortStock(string ingredientName, int need, int have)
        {
            string name = (ingredientName ?? "").Trim();
            int n = need < 0 ? 0 : need;
            int h = have < 0 ? 0 : have;
            return Clip("Need " + n.ToString(CultureInfo.InvariantCulture) + " \u00D7 " + name + " \u2014 "
                + h.ToString(CultureInfo.InvariantCulture) + " in stock.", RowMaxChars);
        }

        /// <summary>"Too many mix-ins — max 2." (clipped to 48).</summary>
        public static string TooManyMixIns(int max)
        {
            int m = max < 0 ? 0 : max;
            return Clip("Too many mix-ins \u2014 max " + m.ToString(CultureInfo.InvariantCulture) + ".", RowMaxChars);
        }

        /// <summary>
        /// Success line: "Mixed 1 × House Elixir — Flaming → Wired (Q100)." without a batch name,
        /// "Mixed 'Spur Special' — Flaming → Wired (Q100)." with one (the batch name replaces the
        /// product prefix, so long names do not blow the 48-char budget). No effects -> "no effect".
        /// Clipped to FeedbackMaxChars.
        /// </summary>
        public static string MixedFeedback(string productName, string batchName, string effectSummary, int qualityPercent)
        {
            string name = SanitizeBatchName(batchName);
            string product = (productName ?? "").Trim();
            string head = name.Length > 0 ? MixedPrefix + "'" + name + "'" : MixedPrefix + "1 \u00D7 " + product;
            string effects = (effectSummary ?? "").Trim();
            if (effects.Length == 0) effects = "no effect";
            int q = qualityPercent < 0 ? 0 : qualityPercent;
            return Clip(head + " \u2014 " + effects + " (Q" + q.ToString(CultureInfo.InvariantCulture) + ").", FeedbackMaxChars);
        }

        /// <summary>
        /// Success line for a batch that had a pour-order rule: the order tag leads right after the item
        /// so it survives the 48-char clip — "Mixed 1 × Small-Batch Bourbon · order +$6 · $34." /
        /// "Mixed 'Spur Special' · clash -$3 · $22." / "Mixed 1 × House Elixir · order tie · $30.".
        /// With no order rule (empty ruleId and 0 bonus) returns the exact 4-argument MixedFeedback line.
        /// Clipped to FeedbackMaxChars.
        /// </summary>
        public static string MixedFeedback(string productName, string batchName, string effectSummary, int qualityPercent,
            string orderRuleId, int orderBonusValue, int price)
        {
            if (orderBonusValue == 0 && string.IsNullOrEmpty((orderRuleId ?? "").Trim()))
                return MixedFeedback(productName, batchName, effectSummary, qualityPercent);
            string name = SanitizeBatchName(batchName);
            string product = (productName ?? "").Trim();
            string head = name.Length > 0 ? MixedPrefix + "'" + name + "'" : MixedPrefix + "1 \u00D7 " + product;
            string tag;
            if (orderBonusValue > 0) tag = OrderTagPrefix + "+$" + orderBonusValue.ToString(CultureInfo.InvariantCulture);
            else if (orderBonusValue < 0) tag = OrderClashTagPrefix + (-orderBonusValue).ToString(CultureInfo.InvariantCulture);
            else tag = OrderTagPrefix + "tie";
            string line = head + Dot + tag;
            if (price > 0) line += Dot + "$" + price.ToString(CultureInfo.InvariantCulture);
            return Clip(line + ".", FeedbackMaxChars);
        }

        /// <summary>Subtitle line: "Base product — House Elixir" or "Pick a base product".</summary>
        public static string Subtitle(RecipeBenchCatalog catalog, string baseProductId)
        {
            RecipeChoice choice = catalog != null ? catalog.FindProduct(baseProductId) : null;
            if (choice == null) return PickBase;
            string name = string.IsNullOrEmpty(choice.displayName) ? choice.id : choice.displayName;
            return Clip("Base product \u2014 " + name, RowMaxChars);
        }

        // ------------------------------------------------------------------ keys

        /// <summary>
        /// Maps a key name (KeyCode.ToString(), e.g. "W", "UpArrow", "X", "N", "Return", "Escape")
        /// + shift flag to a bench action: W/Up = Up, S/Down = Down, A/Left = Left, D/Right = Right,
        /// X/Delete/Backspace = Remove, N = Name, Return/Enter/KeypadEnter = Start (only when not
        /// typing a batch name), Escape = Close. Everything else None.
        /// </summary>
        public static RecipeBenchKey KeyAction(string keyName, bool shift)
        {
            string k = (keyName ?? "").Trim().ToLowerInvariant();
            switch (k)
            {
                case "w":
                case "up":
                case "uparrow":
                    return RecipeBenchKey.Up;
                case "s":
                case "down":
                case "downarrow":
                    return RecipeBenchKey.Down;
                case "a":
                case "left":
                case "leftarrow":
                    return RecipeBenchKey.Left;
                case "d":
                case "right":
                case "rightarrow":
                    return RecipeBenchKey.Right;
                case "x":
                case "delete":
                case "backspace":
                    return RecipeBenchKey.Remove;
                case "n":
                    return RecipeBenchKey.Name;
                case "return":
                case "enter":
                case "keypadenter":
                    return RecipeBenchKey.Start;
                case "escape":
                case "esc":
                    return RecipeBenchKey.Close;
                default:
                    return RecipeBenchKey.None;
            }
        }

        // ------------------------------------------------------------------ clip

        /// <summary>Feedback-row clip (FeedbackMaxChars = 48); null -> "".</summary>
        public static string ClipFeedback(string text)
        {
            return Clip(text ?? "", FeedbackMaxChars);
        }

        /// <summary>Clips text to maxChars: maxChars &lt;= 0 -> ""; longer text -> maxChars - 1 chars (trailing space trimmed) + "…"; null -> "".</summary>
        public static string Clip(string text, int maxChars)
        {
            if (text == null) return "";
            if (maxChars <= 0) return "";
            if (text.Length <= maxChars) return text;
            string head = text.Substring(0, maxChars - 1).TrimEnd();
            return head + Ellipsis;
        }
    }
}
