using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    /// <summary>
    /// One ingredient stack in the player's ingredient inventory (PlayerProgress.ingredients):
    /// ingredient id (IngredientData.id) + count. Flat and serializer-safe: ONE entry per
    /// ingredient id, never one entry per item; list order is acquisition order.
    /// </summary>
    [Serializable]
    public class IngredientStock
    {
        public string ingredientId = "";
        public int count = 0;

        public IngredientStock()
        {
        }

        public IngredientStock(string ingredientId, int count)
        {
            this.ingredientId = ingredientId ?? "";
            this.count = count;
        }
    }

    /// <summary>
    /// Pure list operations over the flat IngredientStock list (counts merged per ingredientId,
    /// first-seen order kept).
    /// </summary>
    public static class IngredientStocks
    {
        /// <summary>Total items across every ingredient.</summary>
        public static int Total(List<IngredientStock> stocks)
        {
            if (stocks == null) return 0;
            int total = 0;
            for (int i = 0; i < stocks.Count; i++)
            {
                IngredientStock s = stocks[i];
                if (s != null && s.count > 0) total += s.count;
            }
            return total;
        }

        public static int CountOf(List<IngredientStock> stocks, string ingredientId)
        {
            if (stocks == null || string.IsNullOrEmpty(ingredientId)) return 0;
            int total = 0;
            for (int i = 0; i < stocks.Count; i++)
            {
                IngredientStock s = stocks[i];
                if (s != null && s.ingredientId == ingredientId && s.count > 0) total += s.count;
            }
            return total;
        }

        /// <summary>Adds `count` items, merging into the existing stack for that ingredient or appending a new one. Ignores count &lt;= 0 or blank ids.</summary>
        public static void Add(List<IngredientStock> stocks, string ingredientId, int count)
        {
            if (stocks == null || count <= 0 || string.IsNullOrEmpty(ingredientId)) return;
            for (int i = 0; i < stocks.Count; i++)
            {
                IngredientStock s = stocks[i];
                if (s != null && s.ingredientId == ingredientId)
                {
                    s.count = s.count > int.MaxValue - count ? int.MaxValue : s.count + count;
                    return;
                }
            }
            stocks.Add(new IngredientStock(ingredientId, count));
        }

        /// <summary>
        /// Removes `count` items of one ingredient when at least that many are in stock. Atomic:
        /// nothing changes and false is returned when there is not enough. Drops the stack when it
        /// reaches zero.
        /// </summary>
        public static bool TryConsume(List<IngredientStock> stocks, string ingredientId, int count)
        {
            if (stocks == null || string.IsNullOrEmpty(ingredientId) || count <= 0) return false;
            for (int i = 0; i < stocks.Count; i++)
            {
                IngredientStock s = stocks[i];
                if (s == null || s.ingredientId != ingredientId) continue;
                if (s.count < count) return false;
                s.count -= count;
                if (s.count <= 0) stocks.RemoveAt(i);
                return true;
            }
            return false;
        }

        /// <summary>
        /// Repairs a deserialised list in place: drops null entries, blank ingredient ids and
        /// non-positive counts, merges duplicate stacks of the same ingredientId, keeps first-seen
        /// order. Used by SaveMigration.Normalise. (Ids that are not in the current catalogue are
        /// kept here — catalogues change between content drops; GameManager only adds/consumes
        /// known ingredient ids.)
        /// </summary>
        public static void Normalise(List<IngredientStock> stocks)
        {
            if (stocks == null) return;
            for (int i = stocks.Count - 1; i >= 0; i--)
            {
                IngredientStock s = stocks[i];
                if (s == null)
                {
                    stocks.RemoveAt(i);
                    continue;
                }
                s.ingredientId = s.ingredientId ?? "";
                if (s.count <= 0 || string.IsNullOrEmpty(s.ingredientId))
                {
                    stocks.RemoveAt(i);
                    continue;
                }
                for (int j = 0; j < i; j++)
                {
                    IngredientStock earlier = stocks[j];
                    if (earlier != null && earlier.ingredientId == s.ingredientId)
                    {
                        earlier.count = earlier.count > int.MaxValue - s.count ? int.MaxValue : earlier.count + s.count;
                        stocks.RemoveAt(i);
                        break;
                    }
                }
            }
        }
    }
}
