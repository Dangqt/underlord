using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    /// <summary>
    /// Wave D (v9) — container operations over ContainerState (racks, safes, trunks, dealer
    /// pouches, pallets). Pure, deterministic, engine-free.
    ///
    /// A container holds `maxSlots` slots; one ItemStack per slot; a stack merges only with the
    /// same strict key (ItemStacks.StackKey) and up to `maxStackPerSlot` pack units (tunable
    /// BalanceConfig.itemStackLimit 20; ItemStacks.DefaultStackLimit when no config is passed).
    /// Every mutating op validates first (atomic refusal on overflow / bad index).
    ///
    /// Kinds + default slots (BalanceConfig): rack small 6 / medium 12 / large 20 (SlotsFor uses
    /// medium; RackSlots(tier) picks 1 small, 2 medium, 3 large), safe 8, trunk 16, dealer pouch 5,
    /// pallet 20.
    /// </summary>
    public static class ContainerRules
    {
        /// <summary>Default slots for a container kind (rack → medium 12; safe 8; trunk 16; dealer 5; pallet 20; else 0).</summary>
        public static int SlotsFor(string kind, BalanceConfig cfg)
        {
            if (cfg == null) return 0;
            if (kind == ContainerKinds.Rack) return Math.Max(1, RackSlots(2, cfg));
            if (kind == ContainerKinds.Safe) return Math.Max(1, cfg.containerSlotsSafe);
            if (kind == ContainerKinds.Trunk) return Math.Max(1, cfg.containerSlotsTrunk);
            if (kind == ContainerKinds.Dealer) return Math.Max(1, cfg.containerSlotsDealer);
            if (kind == ContainerKinds.Pallet) return Math.Max(1, cfg.containerSlotsPallet);
            return 0;
        }

        /// <summary>Rack tier slots by tier index: 1 = small (containerSlotsRackSmall), 2 = medium (containerSlotsRackMedium), 3 = large (containerSlotsRackLarge).</summary>
        public static int RackSlots(int tier, BalanceConfig cfg)
        {
            if (cfg == null) return 0;
            if (tier <= 1) return Math.Max(1, cfg.containerSlotsRackSmall);
            if (tier == 2) return Math.Max(1, cfg.containerSlotsRackMedium);
            return Math.Max(1, cfg.containerSlotsRackLarge);
        }

        /// <summary>Slots currently holding a stack (count &gt; 0).</summary>
        public static int TotalSlotsUsed(ContainerState container)
        {
            if (container == null || container.stacks == null) return 0;
            int used = 0;
            for (int i = 0; i < container.stacks.Count; i++)
            {
                ItemStack s = container.stacks[i];
                if (s != null && s.count > 0) used++;
            }
            return used;
        }

        /// <summary>Free slots (maxSlots - used, never below 0).</summary>
        public static int FreeSlots(ContainerState container)
        {
            if (container == null) return 0;
            int free = container.maxSlots - TotalSlotsUsed(container);
            return free < 0 ? 0 : free;
        }

        /// <summary>Index of the first stack whose strict key equals stackKey, or -1.</summary>
        public static int Find(ContainerState container, string stackKey)
        {
            if (container == null || container.stacks == null || string.IsNullOrEmpty(stackKey)) return -1;
            for (int i = 0; i < container.stacks.Count; i++)
            {
                ItemStack s = container.stacks[i];
                if (s != null && s.count > 0 && ItemStacks.StackKey(s) == stackKey) return i;
            }
            return -1;
        }

        /// <summary>How many new slots adding `stack.count` pack units would need (same-key merge up to maxStackPerSlot first).</summary>
        public static int AdditionalSlotsNeeded(ContainerState container, ItemStack stack, int maxStackPerSlot)
        {
            if (container == null || stack == null || stack.count <= 0) return 0;
            int limit = maxStackPerSlot <= 0 ? ItemStacks.DefaultStackLimit : maxStackPerSlot;
            int free = 0;
            int idx = Find(container, ItemStacks.StackKey(stack));
            if (idx >= 0)
            {
                free = limit - container.stacks[idx].count;
                if (free < 0) free = 0;
            }
            int remaining = stack.count - free;
            if (remaining <= 0) return 0;
            return (remaining + limit - 1) / limit;
        }

        /// <summary>True when the stack (all pack units) fits: enough free slots for the overflow.</summary>
        public static bool CanAdd(ContainerState container, ItemStack stack, int maxStackPerSlot)
        {
            if (container == null || stack == null || stack.count <= 0) return false;
            if (container.stacks == null) return false;
            return AdditionalSlotsNeeded(container, stack, maxStackPerSlot) <= FreeSlots(container);
        }

        /// <summary>Adds pack units: merges into the same-key stack up to maxStackPerSlot, opens new slots for the rest; false (nothing changed) when it does not fit.</summary>
        public static bool Add(ContainerState container, ItemStack stack, int maxStackPerSlot)
        {
            if (container == null || stack == null || stack.count <= 0) return false;
            if (container.stacks == null) container.stacks = new List<ItemStack>();
            if (!CanAdd(container, stack, maxStackPerSlot)) return false;
            int limit = maxStackPerSlot <= 0 ? ItemStacks.DefaultStackLimit : maxStackPerSlot;
            string key = ItemStacks.StackKey(stack);
            int remaining = stack.count;
            int idx = Find(container, key);
            if (idx >= 0)
            {
                int free = limit - container.stacks[idx].count;
                if (free > 0)
                {
                    int take = Math.Min(free, remaining);
                    container.stacks[idx].count += take;
                    remaining -= take;
                }
            }
            while (remaining > 0)
            {
                int take = Math.Min(limit, remaining);
                ItemStack clone = ItemStacks.Clone(stack);
                clone.count = take;
                clone.ingredientIds = ItemStacks.CanonicalIngredients(clone.ingredientIds);
                clone.packageTier = ItemStacks.TierOf(clone);
                container.stacks.Add(clone);
                remaining -= take;
            }
            return true;
        }

        /// <summary>Add with the structural default per-slot limit (ItemStacks.DefaultStackLimit 20).</summary>
        public static bool Add(ContainerState container, ItemStack stack)
        {
            return Add(container, stack, ItemStacks.DefaultStackLimit);
        }

        /// <summary>Removes up to `count` pack units from the stack at slotIndex (empty stack dropped). Returns pack units removed.</summary>
        public static int Remove(ContainerState container, int slotIndex, int count)
        {
            if (container == null || container.stacks == null || count <= 0) return 0;
            if (slotIndex < 0 || slotIndex >= container.stacks.Count) return 0;
            ItemStack s = container.stacks[slotIndex];
            if (s == null || s.count <= 0) return 0;
            int take = Math.Min(count, s.count);
            s.count -= take;
            if (s.count <= 0) container.stacks.RemoveAt(slotIndex);
            return take;
        }

        /// <summary>Units of one item across the container (itemId matches ItemStack.itemId or productId); null/empty itemId = every item.</summary>
        public static int CountUnits(ContainerState container, string itemId)
        {
            if (container == null || container.stacks == null) return 0;
            bool any = string.IsNullOrEmpty(itemId);
            int total = 0;
            for (int i = 0; i < container.stacks.Count; i++)
            {
                ItemStack s = container.stacks[i];
                if (s == null || s.count <= 0) continue;
                if (!any && s.itemId != itemId && s.productId != itemId) continue;
                total += ItemStacks.Units(s);
            }
            return total;
        }

        /// <summary>
        /// Moves `count` pack units from source slot slotIndex into dest (same-key merge, up to
        /// ItemStacks.DefaultStackLimit per slot). Atomic: false (nothing changed) when the slot is
        /// invalid or dest cannot hold all the moved pack units.
        /// </summary>
        public static bool Move(ContainerState source, ContainerState dest, int slotIndex, int count)
        {
            if (source == null || dest == null || source.stacks == null || dest.stacks == null) return false;
            if (count <= 0 || slotIndex < 0 || slotIndex >= source.stacks.Count) return false;
            ItemStack s = source.stacks[slotIndex];
            if (s == null || s.count <= 0) return false;
            int take = Math.Min(count, s.count);
            if (take <= 0) return false;
            ItemStack moved = ItemStacks.Clone(s);
            moved.count = take;
            if (!CanAdd(dest, moved, ItemStacks.DefaultStackLimit)) return false;
            Add(dest, moved, ItemStacks.DefaultStackLimit);
            s.count -= take;
            if (s.count <= 0) source.stacks.RemoveAt(slotIndex);
            return true;
        }

        /// <summary>Compacts: merges same-key stacks up to maxStackPerSlot, drops empty entries, keeps first-seen order.</summary>
        public static void Compact(ContainerState container, int maxStackPerSlot)
        {
            if (container == null) return;
            if (container.stacks == null) { container.stacks = new List<ItemStack>(); return; }
            int limit = maxStackPerSlot <= 0 ? ItemStacks.DefaultStackLimit : maxStackPerSlot;
            List<ItemStack> output = new List<ItemStack>();
            for (int i = 0; i < container.stacks.Count; i++)
            {
                ItemStack s = container.stacks[i];
                if (s == null || s.count <= 0) continue;
                string key = ItemStacks.StackKey(s);
                int remaining = s.count;
                for (int j = 0; j < output.Count && remaining > 0; j++)
                {
                    if (ItemStacks.StackKey(output[j]) != key) continue;
                    int free = limit - output[j].count;
                    if (free <= 0) continue;
                    int take = Math.Min(free, remaining);
                    output[j].count += take;
                    remaining -= take;
                }
                while (remaining > 0)
                {
                    int take = Math.Min(limit, remaining);
                    ItemStack clone = ItemStacks.Clone(s);
                    clone.count = take;
                    output.Add(clone);
                    remaining -= take;
                }
            }
            container.stacks.Clear();
            container.stacks.AddRange(output);
        }

        /// <summary>
        /// Consumes `units` worth of an item from a container (jar / brick pack units are broken
        /// down when the remainder is smaller than a pack: one pack is opened, the requested units
        /// are taken and the leftover is put back as loose pack units). Returns the units taken
        /// (less than requested when the container runs out).
        /// </summary>
        public static int ConsumeUnits(ContainerState container, string itemId, int units, int maxStackPerSlot, out int unitsTaken)
        {
            unitsTaken = 0;
            if (container == null || container.stacks == null || units <= 0 || string.IsNullOrEmpty(itemId)) return 0;
            int limit = maxStackPerSlot <= 0 ? ItemStacks.DefaultStackLimit : maxStackPerSlot;
            int remaining = units;
            int i = 0;
            while (i < container.stacks.Count && remaining > 0)
            {
                ItemStack s = container.stacks[i];
                if (s == null || s.count <= 0) { i++; continue; }
                if (s.itemId != itemId && s.productId != itemId) { i++; continue; }
                int perPack = Packages.UnitsPerPack(ItemStacks.TierOf(s));
                if (perPack == 1)
                {
                    int take = Math.Min(s.count, remaining);
                    s.count -= take;
                    remaining -= take;
                    unitsTaken += take;
                    if (s.count <= 0) container.stacks.RemoveAt(i);
                    else i++;
                    continue;
                }
                int wholePack = Math.Min(s.count, remaining / perPack);
                if (wholePack > 0)
                {
                    s.count -= wholePack;
                    remaining -= wholePack * perPack;
                    unitsTaken += wholePack * perPack;
                    if (s.count <= 0) { container.stacks.RemoveAt(i); continue; }
                }
                if (remaining > 0 && remaining < perPack && s.count > 0)
                {
                    int before = s.count;
                    ItemStack loose = ItemStacks.Clone(s);
                    loose.packageTier = PackageTiers.Loose;
                    loose.count = perPack - remaining;
                    s.count -= 1;
                    bool removed = s.count <= 0;
                    if (removed) container.stacks.RemoveAt(i);
                    if (!Add(container, loose, limit))
                    {
                        if (removed) container.stacks.Insert(i, s);
                        s.count = before;
                        break;
                    }
                    unitsTaken += remaining;
                    remaining = 0;
                    if (!removed) i++;
                    continue;
                }
                i++;
            }
            return unitsTaken;
        }

        /// <summary>Structural repairs for a deserialised container (used by SaveMigration.Normalise).</summary>
        public static void Normalise(ContainerState container)
        {
            if (container == null) return;
            container.id = container.id ?? "";
            container.kind = container.kind ?? "";
            container.cityId = container.cityId ?? "";
            container.siteId = container.siteId ?? "";
            container.ownerId = container.ownerId ?? "";
            if (container.maxSlots < 0) container.maxSlots = 0;
            if (container.stacks == null) container.stacks = new List<ItemStack>();
            for (int i = container.stacks.Count - 1; i >= 0; i--)
            {
                ItemStack s = container.stacks[i];
                if (s == null) { container.stacks.RemoveAt(i); continue; }
                s.itemId = s.itemId ?? "";
                s.productId = s.productId ?? "";
                if (string.IsNullOrEmpty(s.itemId)) s.itemId = s.productId;
                s.productId = s.productId ?? "";
                s.ingredientIds = ItemStacks.CanonicalIngredients(s.ingredientIds);
                s.effectId = s.effectId ?? "";
                if (float.IsNaN(s.quality) || float.IsInfinity(s.quality)) s.quality = 1f;
                if (string.IsNullOrEmpty(s.packageTier) || !PackageTiers.IsKnown(s.packageTier)) s.packageTier = PackageTiers.Loose;
                if (s.count <= 0 || string.IsNullOrEmpty(s.itemId)) container.stacks.RemoveAt(i);
            }
            // Merge duplicates up to the structural pack limit without exceeding maxSlots.
            CompactBounded(container);
        }

        private static void CompactBounded(ContainerState container)
        {
            int limit = ItemStacks.DefaultStackLimit;
            List<ItemStack> output = new List<ItemStack>();
            for (int i = 0; i < container.stacks.Count; i++)
            {
                ItemStack s = container.stacks[i];
                if (s == null || s.count <= 0) continue;
                string key = ItemStacks.StackKey(s);
                int remaining = s.count;
                for (int j = 0; j < output.Count && remaining > 0; j++)
                {
                    if (ItemStacks.StackKey(output[j]) != key) continue;
                    int free = limit - output[j].count;
                    if (free <= 0) continue;
                    int take = Math.Min(free, remaining);
                    output[j].count += take;
                    remaining -= take;
                }
                while (remaining > 0)
                {
                    int take = Math.Min(limit, remaining);
                    ItemStack clone = ItemStacks.Clone(s);
                    clone.count = take;
                    output.Add(clone);
                    remaining -= take;
                }
            }
            container.stacks = output;
        }
    }
}
