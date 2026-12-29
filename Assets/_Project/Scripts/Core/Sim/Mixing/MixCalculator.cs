using System;
using System.Collections.Generic;
using System.Globalization;

namespace Underlord.Core
{
    /// <summary>
    /// Pure mixing math (plan.html section 05). Engine-free and deterministic; the MixStation
    /// minigame (Gameplay) only feeds it a MixedBatch and shows the result.
    ///
    /// Price     = round((product.baseValue + sum(ingredient.valueAdd)) * quality * phaseMult)
    ///             rounded with MidpointRounding.AwayFromZero (half-up for positive values).
    ///             The formula is product-generic: every ProductData uses the same helper, with
    ///             its own baseValue / maxIngredients.
    /// Quality   = product-aware (see UsesShakeQuality):
    ///               mixed-bottle products (ProductData.harvestQuality false, the default):
    ///                 snapped to one of {shakeQualityLow, shakeQualityStandard, shakeQualityHigh}
    ///                 (0.8 / 1.0 / 1.2) within shakeQualitySnapTolerance; anything else rejected;
    ///               harvest products (harvestQuality true):
    ///                 any quality in (0, shakeQualityHigh] is accepted as-is and priced with the
    ///                 same formula (e.g. a producer's bottleQuality + trait chemistryMod).
    /// Phase     = GameClock.PhaseMultiplier(tick): day 1.0, night 1.5.
    ///
    /// POUR ORDER LAYER (the batch's ingredientIds list is the addition order; the MixStation
    /// appends each poured ingredient, bottles store that list as-is, and nothing sorts it):
    ///   O1 Reaction pairs (data-driven on IngredientData.reactionPartnerId / reactionBonusValue):
    ///      when ingredient A is added DIRECTLY BEFORE ingredient B (adjacent in addition order)
    ///      and A.reactionPartnerId == B.id, A.reactionBonusValue is added to the batch value:
    ///        value = product.baseValue + sum(valueAdd) + orderBonusValue
    ///      (reported as MixResult.orderBonusValue; valueAddTotal stays the plain sum). Positive
    ///      = reaction bonus, negative = clash penalty. B before A does NOT fire A's rule. An
    ///      ingredient placed between A and B breaks adjacency. Every matching adjacent pair
    ///      fires once and the deltas sum.
    ///   O2 Dominant tie-break by addition order: the highest-potency ingredient dominates; on a
    ///      potency tie the ingredient added FIRST stays dominant (no id/effectId comparison).
    ///      So the same multiset in another order can change dominantIngredientId / effect.
    ///   O3 Mutation chain trigger by addition order: the chain walks the batch in addition
    ///      order, so when several ingredients can trigger the same chain step, the first-added
    ///      one wins (mix of two triggers in either order can resolve to different effects).
    ///
    /// Quality is never touched by order (it is the shake result, snapped before this call).
    /// Batches with one ingredient, or repeated ingredient lists with no matching adjacent
    /// pair, give exactly the base formula (orderBonusValue 0, orderRuleId "").
    ///
    /// Dominant  = ingredient with the highest potency (ties: first added, see O2).
    /// </summary>
    public static class MixCalculator
    {
        /// <summary>Evaluates a batch at an explicit phase multiplier.</summary>
        public static MixResult Evaluate(MixedBatch batch, BalanceConfig cfg, WorldCatalog catalog, float phaseMultiplier)
        {
            if (cfg == null) throw new ArgumentNullException(nameof(cfg));
            if (catalog == null) return MixResult.Invalid("catalog is null");
            return EvaluateCore(batch, cfg, catalog.products, catalog.ingredients, phaseMultiplier, catalog.mutationRules);
        }

        /// <summary>Evaluates a batch at the current tick's day/night phase multiplier.</summary>
        public static MixResult EvaluateAtTick(MixedBatch batch, BalanceConfig cfg, WorldCatalog catalog, long tick)
        {
            if (cfg == null) throw new ArgumentNullException(nameof(cfg));
            return Evaluate(batch, cfg, catalog, GameClock.PhaseMultiplier(tick, cfg));
        }

        /// <summary>Evaluates a batch against explicit product/ingredient lists.</summary>
        public static MixResult Evaluate(MixedBatch batch, BalanceConfig cfg, IList<ProductData> products, IList<IngredientData> ingredients, float phaseMultiplier)
        {
            return EvaluateCore(batch, cfg, products, ingredients, phaseMultiplier, null);
        }

        private static MixResult EvaluateCore(MixedBatch batch, BalanceConfig cfg, IList<ProductData> products, IList<IngredientData> ingredients, float phaseMultiplier, IList<MutationRuleData> mutationRules)
        {
            if (cfg == null) throw new ArgumentNullException(nameof(cfg));
            if (batch == null) return MixResult.Invalid("batch is null");
            if (float.IsNaN(phaseMultiplier) || float.IsInfinity(phaseMultiplier) || phaseMultiplier <= 0f)
            {
                return MixResult.Invalid("invalid phase multiplier");
            }

            ProductData product = FindProduct(products, batch.productId);
            if (product == null)
            {
                return MixResult.Invalid("unknown product: '" + (batch.productId ?? "") + "'");
            }

            List<string> ids = batch.ingredientIds ?? new List<string>();
            int maxFromConfig = cfg.maxIngredientsPerBottle < 0 ? 0 : cfg.maxIngredientsPerBottle;
            int maxFromProduct = product.maxIngredients > 0 ? product.maxIngredients : maxFromConfig;
            int maxIngredients = Math.Min(maxFromConfig, maxFromProduct);
            if (ids.Count > maxIngredients)
            {
                return MixResult.Invalid("too many ingredients: " + ids.Count.ToString(CultureInfo.InvariantCulture) + " > " + maxIngredients.ToString(CultureInfo.InvariantCulture));
            }

            float quality;
            if (!TryQuality(batch.quality, product, cfg, out quality))
            {
                if (UsesShakeQuality(product))
                {
                    return MixResult.Invalid("shake quality " + batch.quality.ToString("0.###", CultureInfo.InvariantCulture) + " is not one of the allowed values");
                }
                return MixResult.Invalid("quality " + batch.quality.ToString("0.###", CultureInfo.InvariantCulture) + " is outside the allowed range (0, " + MaxQuality(product, cfg).ToString("0.###", CultureInfo.InvariantCulture) + "]");
            }

            List<IngredientData> resolved = new List<IngredientData>(ids.Count);
            int valueAddTotal = 0;
            IngredientData dominant = null;
            int dominantIndex = -1;
            for (int i = 0; i < ids.Count; i++)
            {
                IngredientData ing = FindIngredient(ingredients, ids[i]);
                if (ing == null)
                {
                    return MixResult.Invalid("unknown ingredient at index " + i.ToString(CultureInfo.InvariantCulture) + ": '" + (ids[i] ?? "") + "'");
                }
                resolved.Add(ing);
                valueAddTotal += ing.valueAdd;
                // O2: highest potency dominates; on a potency tie the earlier-added ingredient keeps it.
                if (dominant == null || ing.potency > dominant.potency)
                {
                    dominant = ing;
                    dominantIndex = i;
                }
            }

            // O1: adjacent reaction pairs in addition order (A directly before its partner B).
            int orderBonus = 0;
            int reactionBonusCount = 0;
            int reactionClashCount = 0;
            List<string> notes = new List<string>();
            for (int i = 0; i + 1 < resolved.Count; i++)
            {
                IngredientData a = resolved[i];
                IngredientData b = resolved[i + 1];
                if (string.IsNullOrEmpty(a.reactionPartnerId) || a.reactionPartnerId != b.id) continue;
                if (a.reactionBonusValue == 0) continue;
                orderBonus += a.reactionBonusValue;
                bool clash = a.reactionBonusValue < 0;
                if (clash) reactionClashCount++;
                else reactionBonusCount++;
                notes.Add((clash ? "Clash: " : "Reaction: ") + DisplayName(a) + " before " + DisplayName(b)
                    + " (" + (clash ? "-$" : "+$") + Math.Abs(a.reactionBonusValue).ToString(CultureInfo.InvariantCulture) + ")");
            }

            // O2 note: was the dominant ingredient chosen among equal-potency ingredients by order?
            bool dominantTie = false;
            if (dominant != null)
            {
                for (int j = 0; j < resolved.Count; j++)
                {
                    if (j == dominantIndex) continue;
                    IngredientData other = resolved[j];
                    if (other.potency != dominant.potency) continue;
                    if (other.id == dominant.id && (other.effectId ?? "") == (dominant.effectId ?? "")) continue;
                    dominantTie = true;
                    break;
                }
                if (dominantTie) notes.Add("Tie: " + DisplayName(dominant) + " added first sets the dominant effect");
            }

            MixResult result = new MixResult();
            result.valid = true;
            result.error = "";
            result.productId = product.id ?? "";
            result.quality = quality;
            result.phaseMultiplier = phaseMultiplier;
            result.ingredientCount = ids.Count;
            result.ingredientIds = new List<string>(ids);
            result.baseValue = product.baseValue;
            result.valueAddTotal = valueAddTotal;
            result.orderBonusValue = orderBonus;
            List<string> ruleIds = new List<string>();
            if (reactionBonusCount > 0) ruleIds.Add("reaction");
            if (reactionClashCount > 0) ruleIds.Add("reaction_clash");
            if (dominantTie) ruleIds.Add("dominant_tie");
            result.orderRuleId = string.Join(",", ruleIds.ToArray());
            result.orderNote = string.Join("; ", notes.ToArray());

            // L6 legend batches: legendCapable product + quality >= legendThreshold -> +25% value.
            if (product.legendCapable && cfg.legendThreshold > 0f && quality >= cfg.legendThreshold)
            {
                result.isLegend = true;
                result.legendMultiplier = cfg.legendValueMultiplier > 0f ? cfg.legendValueMultiplier : 1f;
            }
            else
            {
                result.legendMultiplier = 1f;
            }
            // Order bonus/penalty joins the value side of the formula, before quality and phase.
            result.rawPrice = ComputeRawPrice(product.baseValue, valueAddTotal + orderBonus, quality, phaseMultiplier) * (double)result.legendMultiplier;
            result.price = RoundPrice(result.rawPrice);
            if (dominant != null)
            {
                result.dominantIngredientId = dominant.id ?? "";
                result.dominantEffectId = dominant.effectId ?? "";
                result.dominantPotency = dominant.potency;
            }

            // L6 + Wave B mutation chemistry (chains, depth <= mutationMaxChainDepth, default 2):
            //   step 1: dominant effect + a trigger ingredient in the batch -> rule.resultingEffectId.
            //   step 2+: the mutated effect becomes the base of the next rule (same lookup: first
            //            trigger in ADDITION order that matches = O3, catalog rule order), allowed
            //            only when the batch quality reaches BalanceConfig.mutationChainMinPurity
            //            (default 1.10 = 110%) and the previous depth is below mutationMaxChainDepth.
            // Deterministic. crazeWeight accumulates (sum of each step's rule.crazeWeight).
            // MixResult.mutationEffectId is the FINAL effect of the chain; mutationChain lists each
            // step's resulting effect and mutationChainIngredients the trigger used per step.
            if (mutationRules != null && !string.IsNullOrEmpty(result.dominantEffectId))
            {
                int maxDepth = cfg.mutationMaxChainDepth < 1 ? 1 : cfg.mutationMaxChainDepth;
                string current = result.dominantEffectId;
                float craze = 0f;
                for (int depth = 0; depth < maxDepth; depth++)
                {
                    if (depth >= 1 && quality + 1e-5f < cfg.mutationChainMinPurity) break;
                    bool found = false;
                    string nextEffect = "";
                    string usedIngredient = "";
                    float stepCraze = 0f;
                    for (int m = 0; m < ids.Count && !found; m++)
                    {
                        for (int r = 0; r < mutationRules.Count; r++)
                        {
                            MutationRuleData rule = mutationRules[r];
                            if (rule == null) continue;
                            if (string.IsNullOrEmpty(rule.resultingEffectId)) continue;
                            if (rule.baseEffectId == current && rule.ingredientId == ids[m])
                            {
                                nextEffect = rule.resultingEffectId;
                                stepCraze = rule.crazeWeight;
                                usedIngredient = ids[m];
                                found = true;
                                break;
                            }
                        }
                    }
                    if (!found) break;
                    result.mutationChain.Add(nextEffect);
                    result.mutationChainIngredients.Add(usedIngredient);
                    craze += stepCraze;
                    current = nextEffect;
                }
                result.mutationDepth = result.mutationChain.Count;
                if (result.mutationDepth > 0)
                {
                    result.mutationEffectId = current;
                    result.crazeWeight = craze;
                }
            }
            result.resolvedEffectId = !string.IsNullOrEmpty(result.mutationEffectId) ? result.mutationEffectId : result.dominantEffectId;
            return result;
        }

        /// <summary>
        /// Product-aware maximum quality: harvest products accept up to shakeQualityHigh (1.2),
        /// except legendCapable products (ProductData.legendCapable), which accept up to
        /// BalanceConfig.maxLegendQuality (1.5). Shake products are not quality-ranged (they snap).
        /// </summary>
        public static float MaxQuality(ProductData product, BalanceConfig cfg)
        {
            float high = cfg != null && cfg.shakeQualityHigh > 0f ? cfg.shakeQualityHigh : 1f;
            if (product != null && product.legendCapable && cfg != null && cfg.maxLegendQuality > high) return cfg.maxLegendQuality;
            return high;
        }

        /// <summary>Raw (unrounded) price: (baseValue + valueAddTotal) * quality * phaseMultiplier.</summary>
        public static double ComputeRawPrice(int baseValue, int valueAddTotal, float quality, float phaseMultiplier)
        {
            long value = (long)baseValue + valueAddTotal;
            return value * (double)quality * (double)phaseMultiplier;
        }

        /// <summary>Final price: nearest whole dollar, midpoints away from zero, never below 0.</summary>
        public static int RoundPrice(double rawPrice)
        {
            if (double.IsNaN(rawPrice) || rawPrice <= 0d) return 0;
            double rounded = Math.Round(rawPrice, MidpointRounding.AwayFromZero);
            if (rounded > int.MaxValue) return int.MaxValue;
            return (int)rounded;
        }

        /// <summary>
        /// Snaps a raw shake-bar quality to the nearest allowed quality within
        /// cfg.shakeQualitySnapTolerance. Returns false when it is not close to any allowed value.
        /// </summary>
        public static bool TrySnapQuality(float rawQuality, BalanceConfig cfg, out float snapped)
        {
            snapped = cfg.shakeQualityStandard;
            if (float.IsNaN(rawQuality) || float.IsInfinity(rawQuality)) return false;
            float[] allowed = { cfg.shakeQualityLow, cfg.shakeQualityStandard, cfg.shakeQualityHigh };
            float tolerance = Math.Abs(cfg.shakeQualitySnapTolerance);
            float bestDistance = float.MaxValue;
            bool found = false;
            for (int i = 0; i < allowed.Length; i++)
            {
                float distance = Math.Abs(rawQuality - allowed[i]);
                if (distance <= tolerance && distance < bestDistance)
                {
                    bestDistance = distance;
                    snapped = allowed[i];
                    found = true;
                }
            }
            return found;
        }

        /// <summary>True when the value is exactly one of the three allowed shake qualities (within tiny float tolerance).</summary>
        public static bool IsShakeQuality(float quality, BalanceConfig cfg)
        {
            float snapped;
            if (!TrySnapQuality(quality, cfg, out snapped)) return false;
            return Math.Abs(snapped - quality) <= 1e-6f;
        }

        // ------------------------------------------------------------------ product-aware quality (L2)

        /// <summary>
        /// True when a product's quality is a shake quality (snapped to the allowed set — mixed
        /// bottles, the default), false for a harvest-quality product (ProductData.harvestQuality:
        /// any quality in (0, shakeQualityHigh], e.g. a producer's bottleQuality + trait modifier).
        /// A null product behaves like a shake-quality product.
        /// </summary>
        public static bool UsesShakeQuality(ProductData product)
        {
            return product == null || !product.harvestQuality;
        }

        /// <summary>
        /// Product-aware float quality check:
        ///   shake products  — TrySnapQuality (the value must be within tolerance of 0.8/1.0/1.2);
        ///   harvest products — any finite quality in (0, shakeQualityHigh], returned as-is
        ///                      (clamped to shakeQualityHigh at the very top of the range).
        /// </summary>
        public static bool TryQuality(float rawQuality, ProductData product, BalanceConfig cfg, out float quality)
        {
            if (cfg == null) throw new ArgumentNullException(nameof(cfg));
            if (UsesShakeQuality(product)) return TrySnapQuality(rawQuality, cfg, out quality);
            quality = 0f;
            if (float.IsNaN(rawQuality) || float.IsInfinity(rawQuality)) return false;
            float high = MaxQuality(product, cfg);
            if (rawQuality <= 0f || rawQuality > high + 1e-4f) return false;
            quality = rawQuality > high ? high : rawQuality;
            return true;
        }

        /// <summary>
        /// Product-aware integer-percent quality (BottleStock.qualityPercent):
        ///   shake products  — TryQualityPercent(rawQuality, cfg, out percent) (snapped set);
        ///   harvest products — round(quality * 100), 1..round(shakeQualityHigh * 100).
        /// </summary>
        public static bool TryQualityPercent(float rawQuality, ProductData product, BalanceConfig cfg, out int qualityPercent)
        {
            qualityPercent = 0;
            if (cfg == null) throw new ArgumentNullException(nameof(cfg));
            if (UsesShakeQuality(product)) return TryQualityPercent(rawQuality, cfg, out qualityPercent);
            float quality;
            if (!TryQuality(rawQuality, product, cfg, out quality)) return false;
            qualityPercent = MaxHarvestQualityPercent(cfg, product, quality);
            return true;
        }

        /// <summary>
        /// Product-aware check of a stored integer percent:
        ///   shake products  — exact member of the allowed set (IsQualityPercent);
        ///   harvest products — 1..round(shakeQualityHigh * 100).
        /// </summary>
        public static bool IsQualityPercent(int qualityPercent, ProductData product, BalanceConfig cfg)
        {
            if (cfg == null) throw new ArgumentNullException(nameof(cfg));
            if (UsesShakeQuality(product)) return IsQualityPercent(qualityPercent, cfg);
            return qualityPercent >= 1 && qualityPercent <= MaxHarvestQualityPercent(cfg, product, MaxQuality(product, cfg));
        }

        private static int MaxHarvestQualityPercent(BalanceConfig cfg, ProductData product, float quality)
        {
            float high = MaxQuality(product, cfg);
            if (quality > high) quality = high;
            int percent = (int)Math.Round(quality * 100.0, MidpointRounding.AwayFromZero);
            if (percent < 1) percent = 1;
            return percent;
        }

        /// <summary>
        /// Snaps a float shake quality to the allowed set and returns it as an integer percent
        /// (80 / 100 / 120 by default) — the representation BottleStock persists so the value
        /// round-trips exactly through every save serializer. False when not near an allowed quality.
        /// </summary>
        public static bool TryQualityPercent(float rawQuality, BalanceConfig cfg, out int qualityPercent)
        {
            qualityPercent = 0;
            if (cfg == null) throw new ArgumentNullException(nameof(cfg));
            float snapped;
            if (!TrySnapQuality(rawQuality, cfg, out snapped)) return false;
            qualityPercent = (int)Math.Round(snapped * 100.0, MidpointRounding.AwayFromZero);
            return true;
        }

        /// <summary>Float shake quality for an integer percent (80 -> 0.8f, 100 -> 1.0f, 120 -> 1.2f).</summary>
        public static float QualityFromPercent(int qualityPercent)
        {
            return qualityPercent / 100f;
        }

        /// <summary>Integer percent of the configured standard shake quality (100 by default).</summary>
        public static int StandardQualityPercent(BalanceConfig cfg)
        {
            if (cfg == null) throw new ArgumentNullException(nameof(cfg));
            return (int)Math.Round(cfg.shakeQualityStandard * 100.0, MidpointRounding.AwayFromZero);
        }

        /// <summary>True when the integer percent is exactly one of the allowed shake qualities (80 / 100 / 120 by default).</summary>
        public static bool IsQualityPercent(int qualityPercent, BalanceConfig cfg)
        {
            int snapped;
            return TryQualityPercent(QualityFromPercent(qualityPercent), cfg, out snapped) && snapped == qualityPercent;
        }

        /// <summary>
        /// Stable recipe identity for "first sale of a new recipe" XP: product id plus the
        /// ingredient ids in ADDITION order (duplicates kept, null -> ""). Quality is not part of
        /// the recipe. Order matters because the pour-order layer changes value and effect, so
        /// [a, b] and [b, a] are two different recipes.
        /// </summary>
        public static string RecipeKey(MixedBatch batch)
        {
            if (batch == null) return "";
            string productId = batch.productId ?? "";
            List<string> ids = new List<string>();
            if (batch.ingredientIds != null)
            {
                for (int i = 0; i < batch.ingredientIds.Count; i++) ids.Add(batch.ingredientIds[i] ?? "");
            }
            return productId + "|" + string.Join(",", ids.ToArray());
        }

        private static string DisplayName(IngredientData ingredient)
        {
            if (ingredient == null) return "";
            if (!string.IsNullOrEmpty(ingredient.displayName)) return ingredient.displayName;
            return ingredient.id ?? "";
        }

        private static ProductData FindProduct(IList<ProductData> products, string id)
        {
            if (products == null || string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < products.Count; i++)
            {
                ProductData p = products[i];
                if (p != null && p.id == id) return p;
            }
            return null;
        }

        private static IngredientData FindIngredient(IList<IngredientData> ingredients, string id)
        {
            if (ingredients == null || string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < ingredients.Count; i++)
            {
                IngredientData ing = ingredients[i];
                if (ing != null && ing.id == id) return ing;
            }
            return null;
        }
    }
}
