using System;
using System.Collections.Generic;
using System.Globalization;
using Underlord.Core;

namespace Underlord.UI
{
    /// <summary>
    /// Engine-free prediction of one bench recipe: MixCalculator's dominant effect + mutation
    /// chain at the bench's mix quality (Q100 = BalanceConfig.shakeQualityStandard), the purity
    /// gate probe (a chain step reachable only above BalanceConfig.mutationChainMinPurity, 1.10
    /// by default), the product's mix-in cap and (informational) the mix-in ingredient names.
    /// Read-only snapshot; never mutates Core state.
    /// </summary>
    public sealed class RecipeBenchPrediction
    {
        public bool valid;
        /// <summary>Core / validation reason when invalid ("" when the base product is empty or unknown — see Validate for Pick a base product.).</summary>
        public string error = "";
        public string baseProductId = "";
        public string baseProductName = "";
        public int maxMixIns;
        public int ingredientCount;
        public List<string> ingredientIds = new List<string>();
        public List<string> ingredientNames = new List<string>();
        public string dominantEffectId = "";
        public string dominantEffectLabel = "";
        /// <summary>Mutation steps applied at the bench quality (Q100): depth <= 2 per Core.</summary>
        public List<string> chainEffectIds = new List<string>();
        public List<string> chainEffectLabels = new List<string>();
        /// <summary>The effect a bottle carries at Q100: final chain effect when mutated, else the dominant effect.</summary>
        public string resolvedEffectId = "";
        public string resolvedEffectLabel = "";
        /// <summary>First chain step reachable only at the purity gate (empty when none / no gate).</summary>
        public string gateEffectId = "";
        public string gateEffectLabel = "";
        public int qualityPercent = 100;
        public int gatePercent = 110;
        /// <summary>MixCalculator price at the bench quality and phase 1.0 (day rate) — includes orderBonusValue.</summary>
        public int price;
        public float quality = 1f;
        /// <summary>Plain sum of the mix-in valueAdd (MixResult.valueAddTotal; excludes the order delta).</summary>
        public int valueAddTotal;
        /// <summary>Pour-order reaction sum from MixCalculator (MixResult.orderBonusValue: + bonus, - clash, 0 none).</summary>
        public int orderBonusValue;
        /// <summary>Pour-order rule ids that applied (MixResult.orderRuleId: "" | "reaction" | "reaction_clash" | "dominant_tie", comma-joined).</summary>
        public string orderRuleId = "";
        /// <summary>Player-facing pour-order explanation from MixResult.orderNote ("Reaction: Chili Honey before Hot Sauce (+$6)"); "" when no order rule applied.</summary>
        public string orderNote = "";

        public bool HasChain { get { return chainEffectIds != null && chainEffectIds.Count > 0; } }
        public bool HasGate { get { return !string.IsNullOrEmpty(gateEffectId); } }

        /// <summary>Effect ids in preview order: dominant, then each chain step.</summary>
        public List<string> PreviewEffectIds()
        {
            return RecipeBenchFormat.PreviewEffectIds(dominantEffectId, chainEffectIds);
        }
    }

    /// <summary>
    /// Pure session state of the open bench screen (selection, slots, batch name, typing flag,
    /// feedback). The UI renders it and feeds input in; every method is deterministic and
    /// testable without Unity. Slot 0 = base product, slots 1..3 = mix-ins ("" = empty).
    /// </summary>
    public sealed class RecipeBenchSession
    {
        public bool IsOpen { get; private set; }
        public string BaseProductId { get; private set; } = "";
        public string MixIn1 { get; private set; } = "";
        public string MixIn2 { get; private set; } = "";
        public string MixIn3 { get; private set; } = "";
        /// <summary>Selected input cell, 0..3 (0 = base product).</summary>
        public int SelectedSlot { get; private set; }
        /// <summary>Batch name — UI-only label (Core has no batch-name field on bottles; see notebook / Sal).</summary>
        public string BatchName { get; private set; } = "";
        /// <summary>True while the batch-name field is being edited (Enter commits, Esc cancels typing only).</summary>
        public bool IsTyping { get; private set; }
        public string Feedback { get; private set; } = "";
        public bool FeedbackIsError { get; private set; }

        private string _nameBeforeTyping = "";

        public void Open()
        {
            IsOpen = true;
            BaseProductId = "";
            MixIn1 = "";
            MixIn2 = "";
            MixIn3 = "";
            SelectedSlot = 0;
            BatchName = "";
            _nameBeforeTyping = "";
            IsTyping = false;
            Feedback = "";
            FeedbackIsError = false;
        }

        public void Close()
        {
            IsOpen = false;
            BaseProductId = "";
            MixIn1 = "";
            MixIn2 = "";
            MixIn3 = "";
            SelectedSlot = 0;
            BatchName = "";
            _nameBeforeTyping = "";
            IsTyping = false;
            Feedback = "";
            FeedbackIsError = false;
        }

        /// <summary>Selects an input cell (clamped to 0..3).</summary>
        public void SelectSlot(int slot)
        {
            if (slot < 0) slot = 0;
            if (slot > RecipeBenchFormat.SlotCount - 1) slot = RecipeBenchFormat.SlotCount - 1;
            SelectedSlot = slot;
        }

        /// <summary>Moves the selection by dy within 0..3 (clamped; returns true when it changed).</summary>
        public bool MoveSlot(int dy)
        {
            int next = SelectedSlot + dy;
            if (next < 0) next = 0;
            if (next > RecipeBenchFormat.SlotCount - 1) next = RecipeBenchFormat.SlotCount - 1;
            if (next == SelectedSlot) return false;
            SelectedSlot = next;
            return true;
        }

        /// <summary>Mix-in id of a slot 1..3 ("" for slot 0 / out of range).</summary>
        public string MixInAt(int slot)
        {
            switch (slot)
            {
                case 1: return MixIn1;
                case 2: return MixIn2;
                case 3: return MixIn3;
                default: return "";
            }
        }

        /// <summary>Active mix-in ids in slot order (slot 1..3, empty slots skipped).</summary>
        public List<string> ChosenIngredients()
        {
            List<string> list = new List<string>(3);
            if (MixIn1.Length > 0) list.Add(MixIn1);
            if (MixIn2.Length > 0) list.Add(MixIn2);
            if (MixIn3.Length > 0) list.Add(MixIn3);
            return list;
        }

        /// <summary>Number of non-empty mix-in slots (0..3).</summary>
        public int CountMixIns()
        {
            int n = 0;
            if (MixIn1.Length > 0) n++;
            if (MixIn2.Length > 0) n++;
            if (MixIn3.Length > 0) n++;
            return n;
        }

        /// <summary>Sets the base product id ("" clears it).</summary>
        public bool SetBase(string productId)
        {
            string id = (productId ?? "").Trim();
            if (id == BaseProductId) return false;
            BaseProductId = id;
            return true;
        }

        /// <summary>Sets the mix-in id of slot 1..3 ("" clears it); false for an out-of-range slot.</summary>
        public bool SetMixIn(int slot, string ingredientId)
        {
            string id = (ingredientId ?? "").Trim();
            switch (slot)
            {
                case 1: if (MixIn1 == id) return true; MixIn1 = id; return true;
                case 2: if (MixIn2 == id) return true; MixIn2 = id; return true;
                case 3: if (MixIn3 == id) return true; MixIn3 = id; return true;
                default: return false;
            }
        }

        /// <summary>
        /// Cycles the active slot: slot 0 cycles the base product through [""] + catalog products,
        /// slots 1..3 cycle the mix-in through [""] + catalog ingredients ("", first, ..., last, "").
        /// Returns true when a value changed (false when the catalog is empty / direction 0).
        /// </summary>
        public bool Cycle(int direction, RecipeBenchCatalog catalog)
        {
            if (catalog == null || direction == 0) return false;
            int step = direction > 0 ? 1 : -1;
            List<string> ids = SelectedSlot == RecipeBenchFormat.BaseSlotIndex ? catalog.ProductIds() : catalog.IngredientIds();
            if (ids.Count == 0) return false;
            string current = SelectedSlot == RecipeBenchFormat.BaseSlotIndex ? BaseProductId : MixInAt(SelectedSlot);
            // candidates index 0 = "" (empty), 1..n = catalog ids
            int currentIndex = 0;
            for (int i = 0; i < ids.Count; i++)
            {
                if (ids[i] == current) { currentIndex = i + 1; break; }
            }
            int count = ids.Count + 1;
            int nextIndex = ((currentIndex + step) % count + count) % count;
            string next = nextIndex == 0 ? "" : ids[nextIndex - 1];
            if (next == current) return false;
            if (SelectedSlot == RecipeBenchFormat.BaseSlotIndex) BaseProductId = next;
            else SetMixIn(SelectedSlot, next);
            return true;
        }

        /// <summary>Clears the active mix-in slot. False on slot 0 (the base product stays) or an already empty slot.</summary>
        public bool RemoveActive()
        {
            if (SelectedSlot == RecipeBenchFormat.BaseSlotIndex) return false;
            if (MixInAt(SelectedSlot).Length == 0) return false;
            return SetMixIn(SelectedSlot, "");
        }

        /// <summary>Live name edit (while typing): strips control chars, collapses spaces, clips to 24. No trim.</summary>
        public void SetBatchNameTyping(string raw)
        {
            BatchName = RecipeBenchFormat.CleanBatchName(raw);
        }

        /// <summary>Final batch name: CleanBatchName + trim.</summary>
        public void CommitBatchName(string raw)
        {
            BatchName = RecipeBenchFormat.SanitizeBatchName(raw);
        }

        /// <summary>Starts editing the batch name (remembers the current value for Esc-cancel).</summary>
        public void BeginTyping()
        {
            _nameBeforeTyping = BatchName;
            IsTyping = true;
        }

        /// <summary>Ends editing: commit = keep the sanitized typed text, cancel = restore the name from before typing.</summary>
        public string EndTyping(bool commit, string typedText)
        {
            if (IsTyping)
            {
                if (commit) BatchName = RecipeBenchFormat.SanitizeBatchName(typedText);
                else BatchName = _nameBeforeTyping;
            }
            IsTyping = false;
            return BatchName;
        }

        /// <summary>Sets the feedback row (clipped to 48; error colours it red).</summary>
        public void SetFeedback(string text, bool error)
        {
            Feedback = RecipeBenchFormat.ClipFeedback(text ?? "");
            FeedbackIsError = error && Feedback.Length > 0;
        }

        public void ClearFeedback()
        {
            Feedback = "";
            FeedbackIsError = false;
        }
    }

    /// <summary>
    /// Engine-free bench operations over the REAL Core (read-only rules + public GameManager
    /// verbs). No UnityEngine types.
    ///
    ///   Snapshot   — WorldCatalog -> RecipeBenchCatalog (products, ingredients, effect names,
    ///                icon ids with aliases).
    ///   Predict    — MixCalculator.Evaluate(MixedBatch(..., gx.shakeQualityStandard), cfg,
    ///                catalog, 1f): dominant effect, mutation chain at Q100, the effect a bottle
    ///                resolves to, the purity-gate step (probe at shakeQualityHigh), the product's
    ///                mix-in cap AND the pour-order result (orderBonusValue / orderRuleId /
    ///                orderNote — the slot order is passed into MixCalculator, so predictions are
    ///                order-correct). Read-only.
    ///   OrderView  — RecipeOrderView for the bench right pane (note line + tone + bonus line +
    ///                price breakdown "Price $34 (incl. +$6 order bonus)").
    ///   Validate   — refusal copy in order: no run -> pick base -> add mix-in -> recipe valid
    ///                (Core error / too many mix-ins) -> ingredient stock -> hotbar room.
    ///   StartMix   — the bench's direct mix at Q100 (a "Good" shake):
    ///                  1. evaluate the batch with MixCalculator (same validation as the station);
    ///                  2. consume one Core ingredient unit per mix-in (GameManager.TryConsumeIngredient
    ///                     — exactly what MixStation.TryCommitIngredient consumes; duplicates need
    ///                     one unit each);
    ///                  3. store the bottle with GameManager.AddBottle(MixedBatch) (validates,
    ///                     merges into the hotbar, raises OnBottlesChanged);
    ///                  4. if AddBottle refuses, refund the consumed ingredients (TryAddIngredient)
    ///                     and return the refusal.
    ///                The base product is NOT consumed: Core's own mix flow (MixStation.LoadBase)
    ///                only validates the product id, so the bench matches that truthfully.
    ///
    /// CORE GAPS for Sal (no Core edits here): there is no GameManager.TryMix(productId,
    /// ingredientIds, quality) verb and no WorldEventTypes mix event — StartMix composes public
    /// Core verbs (single-threaded, with the refund rollback above); the tactile MixStation
    /// minigame remains the other entry (pour/shake; its shake decides Q80/Q100/Q120 — the bench
    /// mixes at Q100, so a Q110+ depth-2 mutation chain step requires the still's Perfect shake).
    /// Batch name has no Core field (BottleStock / ItemStack carry no name) — it is a UI-only
    /// label shown in the feedback line, not stored on the bottle.
    /// </summary>
    public static class RecipeBenchActions
    {
        // ------------------------------------------------------------------ snapshot

        /// <summary>Builds the plain catalog snapshot from Core's WorldCatalog (null-safe: empty snapshot).</summary>
        public static RecipeBenchCatalog Snapshot(WorldCatalog catalog)
        {
            RecipeBenchCatalog snap = new RecipeBenchCatalog();
            if (catalog == null) return snap;
            if (catalog.products != null)
            {
                for (int i = 0; i < catalog.products.Count; i++)
                {
                    ProductData p = catalog.products[i];
                    if (p == null || string.IsNullOrEmpty(p.id)) continue;
                    RecipeChoice c = new RecipeChoice();
                    c.id = p.id;
                    c.displayName = string.IsNullOrEmpty(p.displayName) ? p.id : p.displayName;
                    c.iconId = RecipeBenchFormat.IconAlias(p.id);
                    c.glyph = RecipeBenchFormat.Glyph(c.displayName, p.id);
                    snap.products.Add(c);
                }
            }
            if (catalog.ingredients != null)
            {
                for (int i = 0; i < catalog.ingredients.Count; i++)
                {
                    IngredientData ing = catalog.ingredients[i];
                    if (ing == null || string.IsNullOrEmpty(ing.id)) continue;
                    RecipeChoice c = new RecipeChoice();
                    c.id = ing.id;
                    c.displayName = string.IsNullOrEmpty(ing.displayName) ? ing.id : ing.displayName;
                    c.iconId = RecipeBenchFormat.IconAlias(ing.id);
                    c.glyph = RecipeBenchFormat.Glyph(c.displayName, ing.id);
                    c.effectId = ing.effectId ?? "";
                    c.potency = ing.potency;
                    c.valueAdd = ing.valueAdd;
                    snap.ingredients.Add(c);
                }
            }
            if (catalog.effects != null)
            {
                for (int i = 0; i < catalog.effects.Count; i++)
                {
                    EffectData e = catalog.effects[i];
                    if (e == null || string.IsNullOrEmpty(e.id)) continue;
                    snap.effectDisplayNames[e.id] = string.IsNullOrEmpty(e.displayName) ? e.id : e.displayName;
                }
            }
            return snap;
        }

        // ------------------------------------------------------------------ prediction

        /// <summary>Effect display label from the catalog (falls back to the id; "" for empty).</summary>
        public static string EffectLabel(WorldCatalog catalog, string effectId)
        {
            string id = (effectId ?? "").Trim();
            if (id.Length == 0) return "";
            EffectData e = catalog != null ? catalog.FindEffect(id) : null;
            if (e != null && !string.IsNullOrEmpty(e.displayName)) return e.displayName;
            return id;
        }

        /// <summary>
        /// Predicts the recipe at the bench quality (Q100 = cfg.shakeQualityStandard). Null-safe:
        /// invalid prediction with error "" when the base is empty / unknown / no config/catalog,
        /// Core's validation error when the recipe itself is invalid.
        /// </summary>
        public static RecipeBenchPrediction Predict(WorldCatalog catalog, BalanceConfig cfg, string baseProductId, IList<string> ingredientIds)
        {
            RecipeBenchPrediction p = new RecipeBenchPrediction();
            List<string> ids = CleanIds(ingredientIds);
            p.ingredientIds = ids;
            p.ingredientCount = ids.Count;
            p.baseProductId = (baseProductId ?? "").Trim();
            int cfgCap = cfg != null && cfg.maxIngredientsPerBottle > 0 ? cfg.maxIngredientsPerBottle : 0;
            p.maxMixIns = cfgCap;
            if (cfg != null) p.gatePercent = (int)Math.Round(cfg.mutationChainMinPurity * 100.0, MidpointRounding.AwayFromZero);
            if (catalog == null || cfg == null) return p;
            ProductData product = p.baseProductId.Length > 0 ? catalog.FindProduct(p.baseProductId) : null;
            if (product == null) return p;
            p.baseProductId = product.id ?? p.baseProductId;
            p.baseProductName = string.IsNullOrEmpty(product.displayName) ? product.id : product.displayName;
            int prodCap = product.maxIngredients > 0 ? product.maxIngredients : cfgCap;
            p.maxMixIns = Math.Min(cfgCap, prodCap);
            for (int i = 0; i < ids.Count; i++)
            {
                IngredientData ing = catalog.FindIngredient(ids[i]);
                p.ingredientNames.Add(ing != null && !string.IsNullOrEmpty(ing.displayName) ? ing.displayName : ids[i]);
            }

            float standard = cfg.shakeQualityStandard;
            MixedBatch batch = new MixedBatch(p.baseProductId, ids, standard);
            MixResult mix = MixCalculator.Evaluate(batch, cfg, catalog, 1f);
            if (!mix.valid)
            {
                p.error = string.IsNullOrEmpty(mix.error) ? "" : mix.error;
                return p;
            }
            p.valid = true;
            p.quality = mix.quality;
            p.qualityPercent = BottleStock.QualityPercentOf(mix.quality);
            p.price = mix.price;
            p.valueAddTotal = mix.valueAddTotal;
            p.orderBonusValue = mix.orderBonusValue;
            p.orderRuleId = mix.orderRuleId ?? "";
            p.orderNote = mix.orderNote ?? "";
            p.dominantEffectId = mix.dominantEffectId ?? "";
            p.dominantEffectLabel = EffectLabel(catalog, p.dominantEffectId);
            p.resolvedEffectId = mix.resolvedEffectId ?? "";
            p.resolvedEffectLabel = EffectLabel(catalog, p.resolvedEffectId);
            if (mix.mutationChain != null)
            {
                for (int i = 0; i < mix.mutationChain.Count; i++)
                {
                    p.chainEffectIds.Add(mix.mutationChain[i] ?? "");
                    p.chainEffectLabels.Add(EffectLabel(catalog, mix.mutationChain[i]));
                }
            }

            // Purity gate probe: does a higher shake quality (shakeQualityHigh, default 1.2) unlock
            // an extra chain step that Q100 cannot reach (mutationChainMinPurity default 1.10)?
            float high = cfg.shakeQualityHigh;
            if (high + 1e-5f >= cfg.mutationChainMinPurity && high > standard + 1e-5f)
            {
                MixResult hi = MixCalculator.Evaluate(new MixedBatch(p.baseProductId, ids, high), cfg, catalog, 1f);
                if (hi.valid && hi.mutationChain != null && hi.mutationChain.Count > p.chainEffectIds.Count)
                {
                    string gateId = hi.mutationChain[p.chainEffectIds.Count] ?? "";
                    if (gateId.Length > 0)
                    {
                        p.gateEffectId = gateId;
                        p.gateEffectLabel = EffectLabel(catalog, gateId);
                    }
                }
            }
            return p;
        }

        /// <summary>Prediction for a session's current slots.</summary>
        public static RecipeBenchPrediction Predict(WorldCatalog catalog, BalanceConfig cfg, RecipeBenchSession session)
        {
            if (session == null) return new RecipeBenchPrediction();
            return Predict(catalog, cfg, session.BaseProductId, session.ChosenIngredients());
        }

        /// <summary>
        /// Pour-order view-model (note line / tone / bonus line / price breakdown) for a prediction,
        /// from Core's orderNote / orderRuleId / orderBonusValue and the predicted price (already
        /// includes the order delta). Invalid prediction -> price 0 and an empty order block. Null-safe.
        /// </summary>
        public static RecipeOrderView OrderView(RecipeBenchPrediction prediction)
        {
            if (prediction == null) return RecipeBenchFormat.OrderView("", "", 0, 0);
            return RecipeBenchFormat.OrderView(prediction.orderNote, prediction.orderRuleId, prediction.orderBonusValue,
                prediction.valid ? prediction.price : 0);
        }

        // ------------------------------------------------------------------ stock + hotbar helpers

        /// <summary>Distinct ingredient ids of a mix-in list with their required units (slot order, duplicates counted).</summary>
        public static List<string> NeedIds(IList<string> ingredientIds, List<int> counts)
        {
            List<string> ids = new List<string>();
            if (counts != null) counts.Clear();
            if (ingredientIds == null) return ids;
            for (int i = 0; i < ingredientIds.Count; i++)
            {
                string id = (ingredientIds[i] ?? "").Trim();
                if (id.Length == 0) continue;
                int index = ids.IndexOf(id);
                if (index < 0)
                {
                    ids.Add(id);
                    if (counts != null) counts.Add(1);
                }
                else if (counts != null)
                {
                    counts[index] = counts[index] + 1;
                }
            }
            return ids;
        }

        /// <summary>Total mix-in units a recipe consumes (duplicates counted).</summary>
        public static int TotalNeed(IList<string> ingredientIds)
        {
            if (ingredientIds == null) return 0;
            int n = 0;
            for (int i = 0; i < ingredientIds.Count; i++)
            {
                if (!string.IsNullOrEmpty((ingredientIds[i] ?? "").Trim())) n++;
            }
            return n;
        }

        /// <summary>Units the player can actually put toward this recipe: min(have, need) summed over distinct ingredients.</summary>
        public static int AvailableFor(GameManager gm, IList<string> ingredientIds)
        {
            if (gm == null || gm.State == null || gm.State.player == null) return 0;
            List<int> counts = new List<int>();
            List<string> ids = NeedIds(ingredientIds, counts);
            int total = 0;
            for (int i = 0; i < ids.Count; i++)
            {
                int have = gm.GetIngredientCount(ids[i]);
                total += have < counts[i] ? have : counts[i];
            }
            return total;
        }

        /// <summary>Can one bottle of this recipe fit in the hotbar (pack cap + slot model, same rules as TryAddToHotbar)?</summary>
        public static bool HotbarHasRoom(GameManager gm, RecipeBenchPrediction prediction)
        {
            if (gm == null || gm.State == null || gm.State.player == null || gm.Config == null || prediction == null) return false;
            if (!prediction.valid) return false;
            if ((long)gm.BottleCount + 1 > gm.BottleCapacity) return false;
            int slots = gm.Config.hotbarSlots;
            if (slots <= 0) return true;
            List<BottleStock> bottles = gm.State.player.bottles;
            if (bottles == null) bottles = new List<BottleStock>();
            int perSlot = gm.Config.itemStackLimit > 0 ? gm.Config.itemStackLimit : ItemStacks.DefaultStackLimit;
            List<string> canonical = BottleStocks.CanonicalIngredients(prediction.ingredientIds);
            int need = BottleStocks.AdditionalSlotsNeeded(bottles, prediction.baseProductId, canonical,
                prediction.qualityPercent, PackageTiers.Loose, 1, perSlot);
            return bottles.Count + need <= slots;
        }

        // ------------------------------------------------------------------ validation + mix

        /// <summary>
        /// Refusal copy for the current slots ("" = ready to mix). Order: no run, pick a base
        /// product, add at least 1 mix-in, recipe invalid (too many mix-ins / Core error), missing
        /// ingredient stock (No X in stock. / Need n × X — h in stock.), hotbar full. Null-safe.
        /// </summary>
        public static string Validate(GameManager gm, string baseProductId, IList<string> ingredientIds, RecipeBenchCatalog snapshot, RecipeBenchPrediction prediction)
        {
            if (gm == null || gm.State == null || gm.State.player == null || gm.Config == null || gm.Catalog == null || snapshot == null)
                return RecipeBenchFormat.NoRunActive;
            string baseId = (baseProductId ?? "").Trim();
            if (baseId.Length == 0 || snapshot.FindProduct(baseId) == null) return RecipeBenchFormat.PickBase;
            List<string> ids = CleanIds(ingredientIds);
            if (ids.Count == 0) return RecipeBenchFormat.AddMixIn;
            if (prediction == null) return RecipeBenchFormat.InvalidRecipe;
            if (!prediction.valid)
            {
                string err = prediction.error ?? "";
                if (err.StartsWith("too many ingredients", StringComparison.Ordinal))
                    return RecipeBenchFormat.TooManyMixIns(prediction.maxMixIns);
                if (err.Length > 0) return RecipeBenchFormat.Clip(err, RecipeBenchFormat.RowMaxChars);
                return RecipeBenchFormat.InvalidRecipe;
            }
            List<int> counts = new List<int>();
            List<string> needIds = NeedIds(ids, counts);
            for (int i = 0; i < needIds.Count; i++)
            {
                int have = gm.GetIngredientCount(needIds[i]);
                if (have >= counts[i]) continue;
                string name = IngredientName(snapshot, needIds[i]);
                return have <= 0 ? RecipeBenchFormat.NoStock(name) : RecipeBenchFormat.ShortStock(name, counts[i], have);
            }
            if (!HotbarHasRoom(gm, prediction)) return RecipeBenchFormat.HotbarFull;
            return "";
        }

        /// <summary>Convenience: Validate for a session's current slots.</summary>
        public static string Validate(GameManager gm, RecipeBenchSession session, RecipeBenchCatalog snapshot, RecipeBenchPrediction prediction)
        {
            if (session == null) return RecipeBenchFormat.NoRunActive;
            return Validate(gm, session.BaseProductId, session.ChosenIngredients(), snapshot, prediction);
        }

        /// <summary>
        /// Starts the bench mix (direct Core mix at Q100): validate -> consume one Core ingredient
        /// unit per mix-in (TryConsumeIngredient) -> GameManager.AddBottle(MixedBatch) -> feedback
        /// line. Returns the MixResult on success, null on refusal (feedback = refusal copy, clipped
        /// to 48). AddBottle refusal refunds the consumed ingredients (TryAddIngredient). Null-safe.
        /// </summary>
        public static MixResult StartMix(GameManager gm, string baseProductId, IList<string> ingredientIds, string batchName, out string feedback)
        {
            feedback = "";
            RecipeBenchCatalog snapshot = Snapshot(gm != null ? gm.Catalog : null);
            List<string> ids = CleanIds(ingredientIds);
            RecipeBenchPrediction prediction = Predict(gm != null ? gm.Catalog : null, gm != null ? gm.Config : null, baseProductId, ids);
            string error = Validate(gm, baseProductId, ids, snapshot, prediction);
            if (error.Length > 0)
            {
                feedback = error;
                return null;
            }

            List<int> counts = new List<int>();
            List<string> needIds = NeedIds(ids, counts);
            List<string> consumedIds = new List<string>();
            List<int> consumedCounts = new List<int>();
            for (int i = 0; i < needIds.Count; i++)
            {
                int n = counts[i];
                bool ok = n > 0 && gm.TryConsumeIngredient(needIds[i], n);
                if (!ok)
                {
                    RefundIngredients(gm, consumedIds, consumedCounts);
                    feedback = RecipeBenchFormat.NoStock(IngredientName(snapshot, needIds[i]));
                    return null;
                }
                consumedIds.Add(needIds[i]);
                consumedCounts.Add(n);
            }

            MixedBatch batch = new MixedBatch(prediction.baseProductId, ids, gm.Config.shakeQualityStandard);
            CoreResult added = gm.AddBottle(batch);
            if (!added.success)
            {
                RefundIngredients(gm, consumedIds, consumedCounts);
                feedback = MapAddError(added.error);
                return null;
            }

            MixResult mix = MixCalculator.Evaluate(batch, gm.Config, gm.Catalog, 1f);
            string summary = mix.valid ? RecipeBenchFormat.EffectSummary(snapshot, mix.dominantEffectId, mix.mutationChain) : "";
            int qualityPercent = mix.valid ? BottleStock.QualityPercentOf(mix.quality) : prediction.qualityPercent;
            // Order-sensitive mixing: when a pour-order rule fired the success line carries the order tag
            // ("· order +$6 · $34." / "· clash -$3 · $22." / "· order tie · $30."); otherwise the unchanged line.
            string orderRuleId = mix.valid ? (mix.orderRuleId ?? "") : "";
            int orderBonus = mix.valid ? mix.orderBonusValue : 0;
            int price = mix.valid ? mix.price : prediction.price;
            feedback = RecipeBenchFormat.MixedFeedback(prediction.baseProductName, batchName, summary, qualityPercent, orderRuleId, orderBonus, price);
            return mix;
        }

        /// <summary>Convenience: StartMix for a session's current slots and batch name.</summary>
        public static MixResult StartMix(GameManager gm, RecipeBenchSession session, out string feedback)
        {
            if (session == null)
            {
                feedback = RecipeBenchFormat.NoRunActive;
                return null;
            }
            return StartMix(gm, session.BaseProductId, session.ChosenIngredients(), session.BatchName, out feedback);
        }

        // ------------------------------------------------------------------ internals

        private static List<string> CleanIds(IList<string> ingredientIds)
        {
            List<string> ids = new List<string>();
            if (ingredientIds == null) return ids;
            for (int i = 0; i < ingredientIds.Count; i++)
            {
                string id = (ingredientIds[i] ?? "").Trim();
                if (id.Length > 0) ids.Add(id);
            }
            return ids;
        }

        private static string IngredientName(RecipeBenchCatalog snapshot, string ingredientId)
        {
            RecipeChoice choice = snapshot != null ? snapshot.FindIngredient(ingredientId) : null;
            if (choice != null && !string.IsNullOrEmpty(choice.displayName)) return choice.displayName;
            return ingredientId ?? "";
        }

        private static void RefundIngredients(GameManager gm, List<string> ids, List<int> counts)
        {
            if (gm == null) return;
            for (int i = 0; i < ids.Count; i++)
            {
                try { gm.TryAddIngredient(ids[i], counts[i]); }
                catch (Exception) { /* refund is best-effort; nothing else can fail here */ }
            }
        }

        private static string MapAddError(string error)
        {
            string err = error ?? "";
            if (err.IndexOf("hotbar slots full", StringComparison.Ordinal) >= 0
                || err.IndexOf("bottle capacity reached", StringComparison.Ordinal) >= 0)
                return RecipeBenchFormat.HotbarFull;
            if (err.Length == 0) return RecipeBenchFormat.InvalidRecipe;
            return RecipeBenchFormat.Clip(err, RecipeBenchFormat.RowMaxChars);
        }
    }
}
