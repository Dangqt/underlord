using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    /// <summary>
    /// Wave D (v9) — packaging conversions (compression is the progression; no backpack slots are
    /// bought). Tiers: loose (1 unit) → baggie (1 unit, retail) → jar (5 units) → brick (20 units).
    ///
    /// Bottle-list packing (the hotbar PlayerProgress.bottles or a city crate List&lt;BottleStock&gt;):
    ///   PackInBottles(list, productId, targetTier, maxSlots, perSlotLimit):
    ///     baggie : 1:1 — turns a loose stack into baggies (or merges into an existing baggie stack);
    ///     jar    : consumes 5 loose units of one stack -> 1 jar pack (needs loose units in ONE stack);
    ///     brick  : consumes 20 loose units of one stack -> 1 brick pack.
    ///   Slot limit: maxSlots &gt; 0 enforces the hotbar slot count (list.Count of stacks);
    ///   perSlotLimit caps each stack at itemStackLimit pack units. Atomic: the list is unchanged
    ///   on failure ("no loose '&lt;product&gt;' to pack", "not enough loose '&lt;product&gt;' to pack a
    ///   &lt;tier&gt; (need N)", "slots full (N)").
    ///   City gates (GameManager): jar needs an owned site in the city with labLevel &gt;=
    ///   BalanceConfig.packJarMinLabLevel (default 1); brick needs an owned site whose
    ///   BusinessData.lineId is ProductionLines.Block (the block press room).
    ///
    /// Container unpacking: UnpackInContainer(container, slotIndex, toTier, perSlotLimit) opens
    /// one pack of a higher tier into the next smaller tier: brick -> jar x4, brick -> baggie /
    /// loose x20, jar -> baggie / loose x5, baggie -> loose x1. Atomic; fails "container full"
    /// when the container has no room, "cannot unpack ..." when toTier is not a smaller tier.
    /// </summary>
    public static class PackageRules
    {
        /// <summary>Converts loose units in a bottle list up to targetTier (baggie 1:1, jar 5->1, brick 20->1). Atomic.</summary>
        public static CoreResult PackInBottles(List<BottleStock> stocks, string productId, string targetTier, int maxSlots, int perSlotLimit)
        {
            if (stocks == null) return CoreResult.Fail("inventory unavailable");
            if (string.IsNullOrEmpty(productId)) return CoreResult.Fail("unknown product: ''");
            if (!PackageTiers.IsKnown(targetTier)) return CoreResult.Fail("unknown package tier: '" + (targetTier ?? "") + "'");
            if (targetTier == PackageTiers.Loose) return CoreResult.Fail("cannot pack to loose");
            int perSlot = perSlotLimit > 0 ? perSlotLimit : ItemStacks.DefaultStackLimit;
            List<BottleStock> work = CloneBottles(stocks);
            if (targetTier == PackageTiers.Baggie)
            {
                int idx = -1;
                for (int i = 0; i < work.Count; i++)
                {
                    BottleStock s = work[i];
                    if (s != null && s.productId == productId && BottleTier(s) == PackageTiers.Loose && s.count > 0) { idx = i; break; }
                }
                if (idx < 0) return CoreResult.Fail("no loose '" + productId + "' to pack");
                BottleStock src = work[idx];
                int amount = src.count;
                work.RemoveAt(idx);
                if (!TryAddBottleUnits(work, src, PackageTiers.Baggie, amount, maxSlots, perSlot))
                {
                    return CoreResult.Fail(maxSlots > 0 ? "slots full (" + maxSlots.ToString(System.Globalization.CultureInfo.InvariantCulture) + ")" : "pack could not be placed");
                }
            }
            else
            {
                int units = Packages.UnitsPerPack(targetTier);
                int idx = -1;
                for (int i = 0; i < work.Count; i++)
                {
                    BottleStock s = work[i];
                    if (s != null && s.productId == productId && BottleTier(s) == PackageTiers.Loose && s.count >= units) { idx = i; break; }
                }
                if (idx < 0)
                {
                    return CoreResult.Fail("not enough loose '" + productId + "' to pack a " + targetTier + " (need " + units.ToString(System.Globalization.CultureInfo.InvariantCulture) + ")");
                }
                BottleStock src = work[idx];
                src.count -= units;
                if (src.count <= 0) work.Remove(src);
                if (!TryAddBottleUnits(work, src, targetTier, 1, maxSlots, perSlot))
                {
                    return CoreResult.Fail(maxSlots > 0 ? "slots full (" + maxSlots.ToString(System.Globalization.CultureInfo.InvariantCulture) + ")" : "pack could not be placed");
                }
            }
            CopyBottles(work, stocks);
            return CoreResult.Ok();
        }

        /// <summary>
        /// Opens one pack from container slot slotIndex into the next smaller tier toTier (brick
        /// -> jar x4 / baggie x20 / loose x20; jar -> baggie x5 / loose x5; baggie -> loose x1).
        /// Atomic; the new pack units are merged / placed by ContainerRules.Add.
        /// </summary>
        public static CoreResult UnpackInContainer(ContainerState container, int slotIndex, string toTier, int perSlotLimit)
        {
            if (container == null || container.stacks == null) return CoreResult.Fail("container unavailable");
            if (slotIndex < 0 || slotIndex >= container.stacks.Count) return CoreResult.Fail("unknown container slot " + slotIndex.ToString(System.Globalization.CultureInfo.InvariantCulture));
            ItemStack src = container.stacks[slotIndex];
            if (src == null || src.count <= 0) return CoreResult.Fail("unknown container slot " + slotIndex.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if (!PackageTiers.IsKnown(toTier)) return CoreResult.Fail("unknown package tier: '" + (toTier ?? "") + "'");
            string fromTier = ItemStacks.TierOf(src);
            if (toTier == fromTier) return CoreResult.Fail("already '" + fromTier + "'");
            if (Packages.TierIndex(toTier) >= Packages.TierIndex(fromTier)) return CoreResult.Fail("cannot unpack '" + fromTier + "' to '" + toTier + "' (not a smaller tier)");
            int fromUnits = Packages.UnitsPerPack(fromTier);
            int toUnits = Packages.UnitsPerPack(toTier);
            int made = fromUnits / toUnits;
            if (made * toUnits != fromUnits) return CoreResult.Fail("cannot split '" + fromTier + "' into '" + toTier + "'");
            int limit = perSlotLimit > 0 ? perSlotLimit : ItemStacks.DefaultStackLimit;

            ContainerState work = new ContainerState();
            work.id = container.id;
            work.kind = container.kind;
            work.cityId = container.cityId;
            work.siteId = container.siteId;
            work.ownerId = container.ownerId;
            work.maxSlots = container.maxSlots;
            work.stacks = new List<ItemStack>();
            for (int i = 0; i < container.stacks.Count; i++)
            {
                ItemStack clone = ItemStacks.Clone(container.stacks[i]);
                if (clone != null) work.stacks.Add(clone);
            }
            ItemStack wsrc = work.stacks[slotIndex];
            wsrc.count -= 1;
            if (wsrc.count <= 0) work.stacks.RemoveAt(slotIndex);
            ItemStack opened = ItemStacks.Clone(src);
            opened.packageTier = toTier;
            opened.count = made;
            if (!ContainerRules.Add(work, opened, limit)) return CoreResult.Fail("container full");
            container.stacks.Clear();
            container.stacks.AddRange(work.stacks);
            return CoreResult.Ok();
        }

        /// <summary>Tier of a bottle stock (normalised: empty / unknown -> loose).</summary>
        public static string BottleTier(BottleStock stock)
        {
            if (stock == null || string.IsNullOrEmpty(stock.packageTier) || !PackageTiers.IsKnown(stock.packageTier)) return PackageTiers.Loose;
            return stock.packageTier;
        }

        private static bool TryAddBottleUnits(List<BottleStock> list, BottleStock proto, string tier, int amount, int maxSlots, int perSlotLimit)
        {
            if (amount <= 0) return true;
            int perSlot = perSlotLimit > 0 ? perSlotLimit : ItemStacks.DefaultStackLimit;
            List<string> ingredients = BottleStocks.CanonicalIngredients(proto.ingredientIds);
            int remaining = amount;
            for (int i = 0; i < list.Count && remaining > 0; i++)
            {
                BottleStock s = list[i];
                if (s == null) continue;
                if (s.productId != proto.productId || s.qualityPercent != proto.qualityPercent) continue;
                if (BottleTier(s) != tier) continue;
                if (!SameIngredients(s.ingredientIds, ingredients)) continue;
                int free = perSlot - s.count;
                if (free <= 0) continue;
                int take = Math.Min(free, remaining);
                s.count += take;
                remaining -= take;
            }
            while (remaining > 0)
            {
                if (maxSlots > 0 && list.Count >= maxSlots) return false;
                int take = Math.Min(perSlot, remaining);
                BottleStock created = new BottleStock(proto.productId, ingredients, proto.qualityPercent, take);
                created.packageTier = tier;
                list.Add(created);
                remaining -= take;
            }
            return true;
        }

        private static bool SameIngredients(List<string> a, List<string> b)
        {
            int countA = a == null ? 0 : a.Count;
            int countB = b == null ? 0 : b.Count;
            if (countA != countB) return false;
            for (int i = 0; i < countA; i++)
            {
                if (a[i] != b[i]) return false;
            }
            return true;
        }

        private static List<BottleStock> CloneBottles(List<BottleStock> stocks)
        {
            List<BottleStock> copy = new List<BottleStock>();
            if (stocks == null) return copy;
            for (int i = 0; i < stocks.Count; i++)
            {
                BottleStock s = stocks[i];
                if (s == null) continue;
                BottleStock c = new BottleStock(s.productId, s.ingredientIds, s.qualityPercent, s.count);
                c.packageTier = BottleTier(s);
                copy.Add(c);
            }
            return copy;
        }

        private static void CopyBottles(List<BottleStock> from, List<BottleStock> to)
        {
            to.Clear();
            to.AddRange(from);
        }
    }
}
