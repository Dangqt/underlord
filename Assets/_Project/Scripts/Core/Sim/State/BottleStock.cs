using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    /// <summary>
    /// One recipe stack of identical bottles in a bottle inventory (the player's carried bottles
    /// in PlayerProgress.bottles, or a city's back-room crate in CityState.crate). Flat and
    /// serializer-safe: string product id + ingredient ids (0..3, the recipe) + integer percent
    /// quality + count, stored as ONE entry per (productId, qualityPercent, ingredient set) —
    /// never one entry per bottle.
    ///
    /// ingredientIds keeps the bottle's provenance so a player-mixed bottle round-trips its recipe
    /// and effect: MixStation MixedBatch -> AddBottle(batch) -> stored -> TryTakeBottle -> ToMixedBatch()
    /// -> GameManager.Sell / MixCalculator gives the same price, recipe key and dominant effect.
    /// Stored in ADDITION order (the order the ingredients were poured; null/empty entries dropped,
    /// duplicates kept) because mixing is order-sensitive (MixCalculator O1-O3 reaction pairs,
    /// dominant tie-break, mutation trigger order): [hot_sauce, pickle_juice] and
    /// [pickle_juice, hot_sauce] are DIFFERENT stacks with potentially different prices/effects.
    /// Empty list = a plain bottle (Darlene's production and the base bottle have no ingredients).
    ///
    /// qualityPercent = shake quality x 100: 80 / 100 / 120 for 0.8 / 1.0 / 1.2
    /// (helpers: MixCalculator.TryQualityPercent / QualityFromPercent / IsQualityPercent).
    /// </summary>
    [Serializable]
    public class BottleStock
    {
        public string productId = "";
        public List<string> ingredientIds = new List<string>();
        public int qualityPercent = 100;
        public int count = 0;
        /// <summary>Wave D (v9): packaging tier of this stack — PackageTiers.Loose (default, back-compat), Baggie, Jar or Brick. Part of the stack merge key; a stack is one hotbar / container slot.</summary>
        public string packageTier = "loose";

        public BottleStock()
        {
        }

        public BottleStock(string productId, int qualityPercent, int count)
            : this(productId, null, qualityPercent, count)
        {
        }

        public BottleStock(string productId, IList<string> ingredientIds, int qualityPercent, int count)
        {
            this.productId = productId ?? "";
            this.ingredientIds = BottleStocks.CanonicalIngredients(ingredientIds);
            this.qualityPercent = qualityPercent;
            this.count = count;
        }

        /// <summary>Shake quality as the float MixCalculator / MixedBatch use (qualityPercent / 100f).</summary>
        public float Quality
        {
            get { return qualityPercent / 100f; }
        }

        /// <summary>
        /// The MixedBatch for one of these bottles: productId + ingredientIds in addition order +
        /// float quality. Feed it to MixCalculator.EvaluateAtTick or GameManager.Sell.
        /// </summary>
        public MixedBatch ToMixedBatch()
        {
            return new MixedBatch(productId, ingredientIds, qualityPercent / 100f);
        }

        /// <summary>
        /// Builds a single-bottle BottleStock (count 1) from a MixedBatch: addition order kept,
        /// quality rounded to the nearest integer percent. Null for a null batch or an empty
        /// product id. Does NOT validate ids/quality — use TryFromMixedBatch(batch, cfg, out stock)
        /// or GameManager.AddBottle(batch) for validated conversion.
        /// </summary>
        public static BottleStock FromMixedBatch(MixedBatch batch)
        {
            if (batch == null || string.IsNullOrEmpty(batch.productId)) return null;
            return new BottleStock(batch.productId, batch.ingredientIds, QualityPercentOf(batch.quality), 1);
        }

        /// <summary>
        /// Validated conversion to a single-bottle stack (count 1): product id present, quality
        /// snaps to one of the BalanceConfig shake qualities, ingredient ids are non-empty strings
        /// and at most cfg.maxIngredientsPerBottle. Addition order kept.
        /// </summary>
        public static bool TryFromMixedBatch(MixedBatch batch, BalanceConfig cfg, out BottleStock stock)
        {
            stock = null;
            if (cfg == null) throw new ArgumentNullException(nameof(cfg));
            if (batch == null || string.IsNullOrEmpty(batch.productId)) return false;
            int qualityPercent;
            if (!MixCalculator.TryQualityPercent(batch.quality, cfg, out qualityPercent)) return false;
            int maxIngredients = cfg.maxIngredientsPerBottle < 0 ? 0 : cfg.maxIngredientsPerBottle;
            List<string> raw = batch.ingredientIds;
            if (raw != null)
            {
                if (raw.Count > maxIngredients) return false;
                for (int i = 0; i < raw.Count; i++)
                {
                    if (string.IsNullOrEmpty(raw[i])) return false;
                }
            }
            stock = new BottleStock(batch.productId, raw, qualityPercent, 1);
            return true;
        }

        /// <summary>Integer percent for a float quality: (int)Math.Round(quality * 100, AwayFromZero). 0.8f -> 80, 1.0f -> 100, 1.2f -> 120.</summary>
        public static int QualityPercentOf(float quality)
        {
            if (float.IsNaN(quality) || float.IsInfinity(quality)) return 0;
            return (int)Math.Round(quality * 100.0, MidpointRounding.AwayFromZero);
        }
    }

    /// <summary>
    /// Pure list operations over flat BottleStock lists. Stacks merge per (productId,
    /// qualityPercent, ingredient ids in ADDITION order, package tier); list order is acquisition
    /// order (front of the list is taken / collected first).
    /// </summary>
    public static class BottleStocks
    {
        /// <summary>
        /// Normalises a stored recipe list: null/empty entries dropped, ADDITION ORDER PRESERVED,
        /// duplicates kept. (Name kept for API compatibility: the canonical form of a recipe is
        /// now the stored pour order, because MixCalculator's order layer is order-sensitive.)
        /// </summary>
        public static List<string> CanonicalIngredients(IList<string> ingredientIds)
        {
            List<string> list = new List<string>();
            if (ingredientIds == null) return list;
            for (int i = 0; i < ingredientIds.Count; i++)
            {
                string id = ingredientIds[i];
                if (!string.IsNullOrEmpty(id)) list.Add(id);
            }
            return list;
        }

        /// <summary>Total bottles across all stacks.</summary>
        public static int Total(List<BottleStock> stocks)
        {
            if (stocks == null) return 0;
            int total = 0;
            for (int i = 0; i < stocks.Count; i++)
            {
                BottleStock s = stocks[i];
                if (s != null && s.count > 0) total += s.count;
            }
            return total;
        }

        /// <summary>Loose bottles of this product and quality across every recipe (ingredient lists ignored; packed jar / brick stacks are not counted here — use CountUnits for units across tiers).</summary>
        public static int CountOf(List<BottleStock> stocks, string productId, int qualityPercent)
        {
            if (stocks == null) return 0;
            string id = productId ?? "";
            int total = 0;
            for (int i = 0; i < stocks.Count; i++)
            {
                BottleStock s = stocks[i];
                if (s != null && s.productId == id && s.qualityPercent == qualityPercent && s.count > 0 && PackageRules.BottleTier(s) == PackageTiers.Loose) total += s.count;
            }
            return total;
        }

        /// <summary>Loose bottles of this exact recipe in ADDITION order: product, quality and ingredient list (order-sensitive: [a, b] != [b, a]; loose tier only).</summary>
        public static int CountOf(List<BottleStock> stocks, string productId, int qualityPercent, IList<string> ingredientIds)
        {
            if (stocks == null) return 0;
            string id = productId ?? "";
            List<string> wanted = CanonicalIngredients(ingredientIds);
            int total = 0;
            for (int i = 0; i < stocks.Count; i++)
            {
                BottleStock s = stocks[i];
                if (s == null || s.count <= 0 || s.productId != id || s.qualityPercent != qualityPercent) continue;
                if (PackageRules.BottleTier(s) != PackageTiers.Loose) continue;
                if (SameIngredients(s.ingredientIds, wanted)) total += s.count;
            }
            return total;
        }

        /// <summary>Adds `count` plain bottles (no ingredients), merging into the first matching stack or appending. Ignores count &lt;= 0.</summary>
        public static void Add(List<BottleStock> stocks, string productId, int qualityPercent, int count)
        {
            Add(stocks, productId, null, qualityPercent, count);
        }

        /// <summary>Adds `count` bottles of one recipe (addition order kept), merging into the first matching stack or appending. Ignores count &lt;= 0.</summary>
        public static void Add(List<BottleStock> stocks, string productId, IList<string> ingredientIds, int qualityPercent, int count)
        {
            AddTiered(stocks, productId, ingredientIds, qualityPercent, PackageTiers.Loose, count);
        }

        /// <summary>Adds `count` pack units at a packaging tier (merges with the first stack of the same product + recipe + quality + tier). Ignores count &lt;= 0.</summary>
        public static void AddTiered(List<BottleStock> stocks, string productId, IList<string> ingredientIds, int qualityPercent, string packageTier, int count)
        {
            if (stocks == null || count <= 0) return;
            string id = productId ?? "";
            string tier = string.IsNullOrEmpty(packageTier) || !PackageTiers.IsKnown(packageTier) ? PackageTiers.Loose : packageTier;
            List<string> ingredients = CanonicalIngredients(ingredientIds);
            for (int i = 0; i < stocks.Count; i++)
            {
                BottleStock s = stocks[i];
                if (s == null) continue;
                if (s.productId == id && s.qualityPercent == qualityPercent && PackageRules.BottleTier(s) == tier && SameIngredients(CanonicalIngredients(s.ingredientIds), ingredients))
                {
                    s.count = s.count > int.MaxValue - count ? int.MaxValue : s.count + count;
                    return;
                }
            }
            BottleStock created = new BottleStock(id, ingredients, qualityPercent, count);
            created.packageTier = tier;
            stocks.Add(created);
        }

        /// <summary>Index of the first stack with this strict key (product, ingredients in addition order, quality, tier), or -1.</summary>
        public static int FindIndex(List<BottleStock> stocks, string productId, IList<string> ingredientIds, int qualityPercent, string packageTier)
        {
            if (stocks == null) return -1;
            string id = productId ?? "";
            string tier = string.IsNullOrEmpty(packageTier) || !PackageTiers.IsKnown(packageTier) ? PackageTiers.Loose : packageTier;
            List<string> wanted = CanonicalIngredients(ingredientIds);
            for (int i = 0; i < stocks.Count; i++)
            {
                BottleStock s = stocks[i];
                if (s == null || s.count <= 0) continue;
                if (s.productId != id || s.qualityPercent != qualityPercent) continue;
                if (PackageRules.BottleTier(s) != tier) continue;
                if (SameIngredients(CanonicalIngredients(s.ingredientIds), wanted)) return i;
            }
            return -1;
        }

        /// <summary>New slots needed to add `amount` pack units of this key when each stack holds at most perSlotLimit pack units (0 / negative = unlimited).</summary>
        public static int AdditionalSlotsNeeded(List<BottleStock> stocks, string productId, IList<string> ingredientIds, int qualityPercent, string packageTier, int amount, int perSlotLimit)
        {
            if (amount <= 0) return 0;
            if (perSlotLimit <= 0) return 0;
            int free = TotalFreeSpace(stocks, productId, ingredientIds, qualityPercent, packageTier, perSlotLimit);
            int remaining = amount - free;
            if (remaining <= 0) return 0;
            return (remaining + perSlotLimit - 1) / perSlotLimit;
        }

        /// <summary>Free pack units across every existing stack of the same strict key (product, recipe, quality, tier), each up to perSlotLimit.</summary>
        private static int TotalFreeSpace(List<BottleStock> stocks, string productId, IList<string> ingredientIds, int qualityPercent, string packageTier, int perSlotLimit)
        {
            if (stocks == null || perSlotLimit <= 0) return 0;
            string id = productId ?? "";
            string tier = string.IsNullOrEmpty(packageTier) || !PackageTiers.IsKnown(packageTier) ? PackageTiers.Loose : packageTier;
            List<string> wanted = CanonicalIngredients(ingredientIds);
            int free = 0;
            for (int i = 0; i < stocks.Count; i++)
            {
                BottleStock s = stocks[i];
                if (s == null || s.count <= 0) continue;
                if (s.productId != id || s.qualityPercent != qualityPercent) continue;
                if (PackageRules.BottleTier(s) != tier) continue;
                if (!SameIngredients(CanonicalIngredients(s.ingredientIds), wanted)) continue;
                int space = perSlotLimit - s.count;
                if (space > 0) free += space;
            }
            return free;
        }

        /// <summary>
        /// Adds `amount` pack units filling the matching stack up to perSlotLimit first, then
        /// appending new stacks of at most perSlotLimit pack units. Does NOT check the slot count
        /// (callers check AdditionalSlotsNeeded against their slot limit first).
        /// </summary>
        public static void AddPackUnits(List<BottleStock> stocks, string productId, IList<string> ingredientIds, int qualityPercent, string packageTier, int amount, int perSlotLimit)
        {
            if (stocks == null || amount <= 0) return;
            string id = productId ?? "";
            string tier = string.IsNullOrEmpty(packageTier) || !PackageTiers.IsKnown(packageTier) ? PackageTiers.Loose : packageTier;
            List<string> ingredients = CanonicalIngredients(ingredientIds);
            int limit = perSlotLimit <= 0 ? int.MaxValue : perSlotLimit;
            int remaining = amount;
            // Fill every existing same-key stack that still has room, then open new stacks.
            for (int i = 0; i < stocks.Count && remaining > 0; i++)
            {
                BottleStock s = stocks[i];
                if (s == null || s.count <= 0) continue;
                if (s.productId != id || s.qualityPercent != qualityPercent) continue;
                if (PackageRules.BottleTier(s) != tier) continue;
                if (!SameIngredients(CanonicalIngredients(s.ingredientIds), ingredients)) continue;
                int free = limit - s.count;
                if (free <= 0) continue;
                int take = Math.Min(free, remaining);
                s.count += take;
                remaining -= take;
            }
            while (remaining > 0)
            {
                int take = Math.Min(limit, remaining);
                BottleStock created = new BottleStock(id, ingredients, qualityPercent, take);
                created.packageTier = tier;
                stocks.Add(created);
                remaining -= take;
            }
        }

        /// <summary>Total units of one product across every stack and tier (count x UnitsPerPack).</summary>
        public static int CountUnits(List<BottleStock> stocks, string productId)
        {
            if (stocks == null) return 0;
            string id = productId ?? "";
            int units = 0;
            for (int i = 0; i < stocks.Count; i++)
            {
                BottleStock s = stocks[i];
                if (s == null || s.count <= 0 || s.productId != id) continue;
                units += s.count * Packages.UnitsPerPack(PackageRules.BottleTier(s));
            }
            return units;
        }

        /// <summary>
        /// Removes one bottle from the front of the list (first stack with count &gt; 0) and returns
        /// it as a new single-bottle BottleStock (count 1, recipe copy). False when empty.
        /// </summary>
        public static bool TryTakeOne(List<BottleStock> stocks, out BottleStock taken)
        {
            taken = null;
            if (stocks == null) return false;
            for (int i = 0; i < stocks.Count; i++)
            {
                BottleStock s = stocks[i];
                if (s == null || s.count <= 0)
                {
                    stocks.RemoveAt(i);
                    i--;
                    continue;
                }
                s.count--;
                taken = new BottleStock(s.productId ?? "", s.ingredientIds, s.qualityPercent, 1);
                taken.packageTier = PackageRules.BottleTier(s);
                if (s.count <= 0) stocks.RemoveAt(i);
                return true;
            }
            return false;
        }

        /// <summary>Moves up to maxBottles from the front of `from` into `to` (merging stacks). Returns bottles moved.</summary>
        public static int MoveUpTo(List<BottleStock> from, List<BottleStock> to, int maxBottles)
        {
            if (from == null || to == null || maxBottles <= 0) return 0;
            int moved = 0;
            while (moved < maxBottles)
            {
                BottleStock taken;
                if (!TryTakeOne(from, out taken)) break;
                AddTiered(to, taken.productId, taken.ingredientIds, taken.qualityPercent, taken.packageTier, 1);
                moved++;
            }
            return moved;
        }

        /// <summary>
        /// Repairs a deserialised list in place: drops nulls and non-positive counts, fixes null
        /// product ids, drops null/empty ingredient ids while PRESERVING the stored addition
        /// order, merges duplicate stacks of the same (productId, qualityPercent, ordered
        /// ingredient list), keeps first-seen order. Old saves whose lists were stored in the
        /// former canonical (sorted) order keep that stored order and simply evaluate as that
        /// order. Used by SaveMigration.Normalise.
        /// </summary>
        public static void Normalise(List<BottleStock> stocks)
        {
            if (stocks == null) return;
            for (int i = stocks.Count - 1; i >= 0; i--)
            {
                BottleStock s = stocks[i];
                if (s == null)
                {
                    stocks.RemoveAt(i);
                    continue;
                }
                s.productId = s.productId ?? "";
                s.ingredientIds = CanonicalIngredients(s.ingredientIds);
                if (string.IsNullOrEmpty(s.packageTier) || !PackageTiers.IsKnown(s.packageTier)) s.packageTier = PackageTiers.Loose;
                if (s.count <= 0)
                {
                    stocks.RemoveAt(i);
                    continue;
                }
                for (int j = 0; j < i; j++)
                {
                    BottleStock earlier = stocks[j];
                    if (earlier == null) continue;
                    if (earlier.productId == s.productId && earlier.qualityPercent == s.qualityPercent
                        && PackageRules.BottleTier(earlier) == PackageRules.BottleTier(s)
                        && SameIngredients(earlier.ingredientIds, s.ingredientIds))
                    {
                        earlier.count = earlier.count > int.MaxValue - s.count ? int.MaxValue : earlier.count + s.count;
                        stocks.RemoveAt(i);
                        break;
                    }
                }
            }
        }

        private static bool SameIngredients(List<string> a, List<string> b)
        {
            if (a == null) return b == null || b.Count == 0;
            if (b == null) return a.Count == 0;
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
            {
                if (a[i] != b[i]) return false;
            }
            return true;
        }
    }
}
