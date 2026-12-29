using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Underlord.Core
{
    /// <summary>
    /// Wave D (v9) — packaging tiers (compression is the inventory progression, not backpack
    /// upgrades): loose (1 unit), baggie (1 unit, retail / hand-to-hand), jar (5 units),
    /// brick (20 units). A slot holds up to BalanceConfig.itemStackLimit (20) pack units, so a
    /// slot of loose units = 20 units, baggies = 20 units, jars = 100 units, bricks = 400 units.
    /// </summary>
    public static class PackageTiers
    {
        public const string Loose = "loose";
        public const string Baggie = "baggie";
        public const string Jar = "jar";
        public const string Brick = "brick";

        public static bool IsKnown(string tier)
        {
            return tier == Loose || tier == Baggie || tier == Jar || tier == Brick;
        }
    }

    /// <summary>Wave D — packaging tier maths: units per pack, tier order, display helpers.</summary>
    public static class Packages
    {
        /// <summary>Units inside one pack of a tier: loose 1, baggie 1, jar 5, brick 20 (unknown = 1).</summary>
        public static int UnitsPerPack(string tier)
        {
            if (tier == PackageTiers.Brick) return 20;
            if (tier == PackageTiers.Jar) return 5;
            return 1;
        }

        /// <summary>Tier ordinal: loose 0, baggie 1, jar 2, brick 3 (unknown = 0).</summary>
        public static int TierIndex(string tier)
        {
            if (tier == PackageTiers.Baggie) return 1;
            if (tier == PackageTiers.Jar) return 2;
            if (tier == PackageTiers.Brick) return 3;
            return 0;
        }

        /// <summary>Tier id for an ordinal 0..3 (out of range clamps to loose / brick); "TierOf".</summary>
        public static string TierOf(int index)
        {
            if (index <= 0) return PackageTiers.Loose;
            if (index == 1) return PackageTiers.Baggie;
            if (index == 2) return PackageTiers.Jar;
            return PackageTiers.Brick;
        }
    }

    /// <summary>
    /// Wave D (v9) — one stack inside a ContainerState (flat, JsonUtility-safe):
    ///   itemId        the item key: for products the productId; for ingredients the ingredient id
    ///   productId     the product id when this is a product stack ("" for a plain ingredient)
    ///   ingredientIds the mix recipe in ADDITION order (null/empty dropped, duplicates kept) — part of the stack key
    ///   effectId      the resolved effect id the batch carries — part of the stack key
    ///   quality       quality float (stored 2 decimals in the stack key so "0.80" and "0.80" merge
    ///                 while 0.8 vs 1.0 or 0.81 vs 0.82 never do)
    ///   packageTier   PackageTiers.Loose / Baggie / Jar / Brick — part of the stack key
    ///   count         number of pack units in the stack (>= 1; <= itemStackLimit per slot)
    ///
    /// Stack key (ItemStacks.StackKey): itemId | ingredient ids in addition order | effectId |
    /// quality (2dp) | package tier — different recipes, ingredient orders, qualities or tiers
    /// NEVER merge into one stack (mixing is order-sensitive, so [a, b] and [b, a] are distinct).
    /// </summary>
    [Serializable]
    public class ItemStack
    {
        public string itemId = "";
        public string productId = "";
        public List<string> ingredientIds = new List<string>();
        public string effectId = "";
        public float quality = 1f;
        public string packageTier = PackageTiers.Loose;
        public int count = 1;

        public ItemStack()
        {
        }

        public ItemStack(string itemId, string productId, IEnumerable<string> ingredientIds, string effectId, float quality, string packageTier, int count)
        {
            this.itemId = itemId ?? "";
            this.productId = productId ?? "";
            this.ingredientIds = ItemStacks.CanonicalIngredients(ingredientIds);
            this.effectId = effectId ?? "";
            this.quality = quality;
            this.packageTier = string.IsNullOrEmpty(packageTier) ? PackageTiers.Loose : packageTier;
            this.count = count;
        }

        /// <summary>Pack units represented by this stack: count x UnitsPerPack(packageTier).</summary>
        public int Units()
        {
            return count * Packages.UnitsPerPack(packageTier);
        }
    }

    /// <summary>Wave D — pure helpers over ItemStack: canonical ingredient lists, the strict stack key, units.</summary>
    public static class ItemStacks
    {
        /// <summary>Structural default per-slot pack limit (mirrors BalanceConfig.itemStackLimit 20).</summary>
        public const int DefaultStackLimit = 20;

        /// <summary>
        /// Normalises a stored recipe list: null/empty entries dropped, ADDITION ORDER PRESERVED,
        /// duplicates kept. (Name kept for API compatibility: the canonical form of a recipe is
        /// the stored pour order — MixCalculator's order layer is order-sensitive.)
        /// </summary>
        public static List<string> CanonicalIngredients(IEnumerable<string> ids)
        {
            List<string> list = new List<string>();
            if (ids == null) return list;
            foreach (string id in ids)
            {
                if (!string.IsNullOrEmpty(id)) list.Add(id);
            }
            return list;
        }

        /// <summary>Tier of a stack, normalised (empty / unknown -> loose).</summary>
        public static string TierOf(ItemStack stack)
        {
            if (stack == null || string.IsNullOrEmpty(stack.packageTier) || !PackageTiers.IsKnown(stack.packageTier)) return PackageTiers.Loose;
            return stack.packageTier;
        }

        /// <summary>
        /// Strict stack key: itemId | ingredient ids in addition order | effectId | quality (2dp,
        /// invariant) | package tier. Stacks merge only when the whole key matches.
        /// </summary>
        public static string StackKey(ItemStack stack)
        {
            if (stack == null) return "";
            string item = !string.IsNullOrEmpty(stack.itemId) ? stack.itemId : (stack.productId ?? "");
            List<string> ingredients = CanonicalIngredients(stack.ingredientIds);
            string recipe = ingredients.Count == 0 ? "" : string.Join(",", ingredients.ToArray());
            float q = float.IsNaN(stack.quality) || float.IsInfinity(stack.quality) ? 1f : stack.quality;
            string quality = q.ToString("0.00", CultureInfo.InvariantCulture);
            return item + "|" + recipe + "|" + (stack.effectId ?? "") + "|" + quality + "|" + TierOf(stack);
        }

        /// <summary>Pack units in a stack (count x UnitsPerPack; 0 for null).</summary>
        public static int Units(ItemStack stack)
        {
            return stack == null ? 0 : stack.count * Packages.UnitsPerPack(TierOf(stack));
        }

        /// <summary>Builds a product stack: itemId = productId, recipe in addition order, resolved effect.</summary>
        public static ItemStack Product(string productId, IEnumerable<string> ingredientIds, string effectId, float quality, string packageTier, int count)
        {
            return new ItemStack(productId ?? "", productId ?? "", ingredientIds, effectId ?? "", quality, packageTier ?? PackageTiers.Loose, count);
        }

        /// <summary>Deep copy of a stack (lists copied).</summary>
        public static ItemStack Clone(ItemStack stack)
        {
            if (stack == null) return null;
            return new ItemStack(stack.itemId, stack.productId, stack.ingredientIds, stack.effectId, stack.quality, stack.packageTier, stack.count);
        }
    }
}
