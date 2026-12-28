using System;
using System.Collections.Generic;
using Underlord.Core;

namespace Underlord.UI
{
    /// <summary>
    /// Pure (engine-free) screen state of the Phase 1 storage screen: open flag, selected panel
    /// (hotbar / container), selected slot, panel dimensions and the feedback line. The
    /// MonoBehaviour (ContainerScreenUI) renders it and feeds it input; every method is
    /// deterministic and testable without Unity.
    ///
    /// Keys are not handled here: ContainerScreenFormat.KeyAction maps key names to a
    /// ContainerScreenKey and the UI calls Select / MoveSelection / SwapPanel / Close accordingly.
    /// </summary>
    public sealed class ContainerScreenState
    {
        public const int DefaultHotbarSlots = 8;
        public const int DefaultContainerSlots = 12;

        /// <summary>True while the storage screen is showing.</summary>
        public bool IsOpen { get; private set; }

        /// <summary>Panel that owns the selection.</summary>
        public ContainerSlotPanel Panel { get; private set; } = ContainerSlotPanel.Hotbar;

        /// <summary>Selected slot index within the active panel (clamped 0..PanelSlotCount-1).</summary>
        public int Slot { get; private set; }

        /// <summary>Container kind of the open screen (trunk / safe / rack / dealer / pallet; "" when closed).</summary>
        public string Kind { get; private set; } = "";

        /// <summary>Id of the open container ("" when closed).</summary>
        public string ContainerId { get; private set; } = "";

        /// <summary>Last feedback line ("" when quiet); consumed by the feedback row.</summary>
        public string Feedback { get; private set; } = "";

        /// <summary>True when the feedback line is an error / refusal (red), false for confirmations (green).</summary>
        public bool FeedbackIsError { get; private set; }

        /// <summary>Active hotbar slots (hotbarSlots x itemStackLimit packs).</summary>
        public int HotbarSlots { get; private set; } = DefaultHotbarSlots;

        /// <summary>Slots of the open container (container.maxSlots).</summary>
        public int ContainerSlots { get; private set; } = DefaultContainerSlots;

        /// <summary>Hotbar grid columns (2).</summary>
        public int HotbarColumns { get; private set; } = ContainerScreenFormat.HotbarColumnsCount;

        /// <summary>Container grid columns (4).</summary>
        public int ContainerColumns { get; private set; } = ContainerScreenFormat.ContainerColumnsCount;

        /// <summary>Opens the screen on a container: selection on hotbar slot 0, feedback cleared.</summary>
        public void Open(string kind, string containerId, int hotbarSlots, int containerSlots)
        {
            IsOpen = true;
            Kind = kind ?? "";
            ContainerId = containerId ?? "";
            Panel = ContainerSlotPanel.Hotbar;
            Slot = 0;
            Feedback = "";
            FeedbackIsError = false;
            SetGrid(hotbarSlots, containerSlots);
        }

        /// <summary>Closes the screen and clears the selection state (feedback kept until the next Open).</summary>
        public void Close()
        {
            IsOpen = false;
            Kind = "";
            ContainerId = "";
            Panel = ContainerSlotPanel.Hotbar;
            Slot = 0;
            Feedback = "";
            FeedbackIsError = false;
        }

        /// <summary>Re-syncs panel sizes (e.g. after the state changed while open); clamps the selection into range.</summary>
        public void SetGrid(int hotbarSlots, int containerSlots)
        {
            HotbarSlots = hotbarSlots < 1 ? 1 : hotbarSlots;
            ContainerSlots = containerSlots < 0 ? 0 : containerSlots;
            HotbarColumns = ContainerScreenFormat.HotbarColumnsCount;
            ContainerColumns = ContainerScreenFormat.ContainerColumnsCount;
            Slot = ClampSlot(Panel, Slot);
        }

        /// <summary>Slots in a panel (hotbar: HotbarSlots; container: ContainerSlots; 0 = empty panel).</summary>
        public int PanelSlotCount(ContainerSlotPanel panel)
        {
            return panel == ContainerSlotPanel.Hotbar ? HotbarSlots : ContainerSlots;
        }

        /// <summary>Grid columns of a panel.</summary>
        public int PanelColumns(ContainerSlotPanel panel)
        {
            return panel == ContainerSlotPanel.Hotbar ? HotbarColumns : ContainerColumns;
        }

        /// <summary>Selects a slot on a panel (clamped to that panel's slot range; no-op on an empty container panel).</summary>
        public void Select(ContainerSlotPanel panel, int slot)
        {
            Panel = panel;
            Slot = ClampSlot(panel, slot);
        }

        /// <summary>
        /// Moves the selection by (dx, dy) inside the active panel's grid (columns x rows): columns
        /// clamp to 0..cols-1, rows clamp to the last row, an index past the slot count clamps to the
        /// last slot. Returns true when the selection changed.
        /// </summary>
        public bool MoveSelection(int dx, int dy)
        {
            int count = PanelSlotCount(Panel);
            if (count <= 0) return false;
            int cols = PanelColumns(Panel);
            if (cols < 1) cols = 1;
            int index = Slot < 0 ? 0 : (Slot >= count ? count - 1 : Slot);
            int col = index % cols;
            int row = index / cols;
            int maxRow = (count - 1) / cols;
            int nextCol = col + dx;
            int nextRow = row + dy;
            if (nextCol < 0) nextCol = 0;
            if (nextCol > cols - 1) nextCol = cols - 1;
            if (nextRow < 0) nextRow = 0;
            if (nextRow > maxRow) nextRow = maxRow;
            int next = nextRow * cols + nextCol;
            if (next >= count) next = count - 1;
            if (next == Slot) return false;
            Slot = next;
            return true;
        }

        /// <summary>Switches between the hotbar and the container panel (selection stays on the same slot index, clamped).</summary>
        public bool SwapPanel()
        {
            ContainerSlotPanel next = Panel == ContainerSlotPanel.Hotbar ? ContainerSlotPanel.Container : ContainerSlotPanel.Hotbar;
            if (PanelSlotCount(next) <= 0) return false;
            if (next == Panel) return false;
            Panel = next;
            Slot = ClampSlot(next, Slot);
            return true;
        }

        /// <summary>Sets the feedback row (text clipped to 48 chars; error colours the row red).</summary>
        public void SetFeedback(string text, bool error)
        {
            Feedback = ContainerScreenFormat.ClipFeedback(text ?? "");
            FeedbackIsError = error && Feedback.Length > 0;
        }

        /// <summary>Clears the feedback row.</summary>
        public void ClearFeedback()
        {
            Feedback = "";
            FeedbackIsError = false;
        }

        private int ClampSlot(ContainerSlotPanel panel, int slot)
        {
            int count = PanelSlotCount(panel);
            if (count <= 0) return 0;
            if (slot < 0) return 0;
            return slot >= count ? count - 1 : slot;
        }
    }

    /// <summary>
    /// Engine-free storage-screen operations over the real Core (GameManager / ContainerRules /
    /// BottleStocks / PackageRules). Quick-move and split between the player hotbar
    /// (PlayerProgress.bottles: one BottleStock per slot, count = pack units, Config.hotbarSlots
    /// slots x Config.itemStackLimit pack units) and a world container (ContainerState.stacks, one
    /// ItemStack per slot).
    ///
    /// CORE GAPS this file works around (documented for Sal; no Core edits here):
    ///   * No GameManager hotbar &lt;-&gt; container move or slot-indexed hotbar helper exists:
    ///     TryMoveItem is container-to-container only and TryTakeBottle takes from the FRONT of
    ///     the carried list. Container -> hotbar uses the public GameManager.TryAddBottle(BottleStock)
    ///     (validates + raises OnBottlesChanged) then ContainerRules.Remove on the container;
    ///     hotbar -> container decrements the BottleStock at the slot and calls ContainerRules.Add,
    ///     then raises GameEvents.RaiseBottlesChanged(carried, crate) exactly like GameManager does.
    ///   * No TrySplitStack / ContainerRules.Split / BottleStocks.Split exists: a split decrements
    ///     the source stack by half and inserts a same-key clone right after it (container.stacks
    ///     or player.bottles), refusing when the container / hotbar is full.
    ///
    /// Quick-move moves as many pack units as fit (same-key merge up to itemStackLimit, then free
    /// slots x itemStackLimit); a partial move leaves the remainder in the source slot; nothing
    /// fits -> feedback "Stack full." (same-key stack at its limit) or "No room in &lt;Dest&gt;.".
    /// Every method returns the pack units moved/split (0 on refusal) and writes the feedback text
    /// (ContainerScreenFormat copy, <= 48 chars). All methods are null-safe.
    /// </summary>
    public static class ContainerScreenActions
    {
        /// <summary>Active hotbar slots: Config.hotbarSlots when &gt; 0, else the legacy slot-less display (max(8, current bottles)).</summary>
        public static int HotbarSlotCount(BalanceConfig cfg, int bottleCount)
        {
            if (cfg != null && cfg.hotbarSlots > 0) return cfg.hotbarSlots;
            return bottleCount > ContainerScreenFormat.HotbarDisplaySlots ? bottleCount : ContainerScreenFormat.HotbarDisplaySlots;
        }

        /// <summary>Pack units per slot: Config.itemStackLimit when &gt; 0, else ItemStacks.DefaultStackLimit (20).</summary>
        public static int PackPerSlot(BalanceConfig cfg)
        {
            return cfg != null && cfg.itemStackLimit > 0 ? cfg.itemStackLimit : ItemStacks.DefaultStackLimit;
        }

        /// <summary>Max pack units a container can hold (maxSlots x itemStackLimit).</summary>
        public static int ContainerCapacityPacks(ContainerState container, BalanceConfig cfg)
        {
            if (container == null) return 0;
            int slots = container.maxSlots < 0 ? 0 : container.maxSlots;
            return slots * PackPerSlot(cfg);
        }

        /// <summary>Max pack units the hotbar can hold (hotbar slots x itemStackLimit).</summary>
        public static int HotbarCapacityPacks(BalanceConfig cfg, int bottleCount)
        {
            return HotbarSlotCount(cfg, bottleCount) * PackPerSlot(cfg);
        }

        /// <summary>Hotbar slot inputs for the view (index = position in PlayerProgress.bottles; empty slots not included).</summary>
        public static List<ContainerSlotInput> HotbarInputs(GameManager gm)
        {
            List<ContainerSlotInput> list = new List<ContainerSlotInput>();
            if (gm == null || gm.State == null || gm.State.player == null) return list;
            List<BottleStock> bottles = gm.State.player.bottles;
            if (bottles == null) return list;
            for (int i = 0; i < bottles.Count; i++)
            {
                BottleStock b = bottles[i];
                if (b == null || b.count <= 0 || string.IsNullOrEmpty(b.productId))
                {
                    // Keep the list index equal to the bottle slot index (view slot i = bottles[i]).
                    list.Add(null);
                    continue;
                }
                ContainerSlotInput input = new ContainerSlotInput();
                input.itemId = b.productId;
                input.displayName = ProductName(gm, b.productId);
                input.packageTier = PackageRules.BottleTier(b);
                input.qualityPercent = b.qualityPercent;
                input.count = b.count;
                input.ingredientCount = b.ingredientIds != null ? b.ingredientIds.Count : 0;
                list.Add(input);
            }
            return list;
        }

        /// <summary>Container slot inputs for the view (index = position in container.stacks; empty slots not included).</summary>
        public static List<ContainerSlotInput> ContainerInputs(GameManager gm, ContainerState container)
        {
            List<ContainerSlotInput> list = new List<ContainerSlotInput>();
            if (container == null || container.stacks == null) return list;
            for (int i = 0; i < container.stacks.Count; i++)
            {
                ItemStack s = container.stacks[i];
                if (s == null || s.count <= 0)
                {
                    list.Add(null);
                    continue;
                }
                string itemId = !string.IsNullOrEmpty(s.itemId) ? s.itemId : (s.productId ?? "");
                if (string.IsNullOrEmpty(itemId))
                {
                    list.Add(null);
                    continue;
                }
                ContainerSlotInput input = new ContainerSlotInput();
                input.itemId = itemId;
                input.displayName = !string.IsNullOrEmpty(s.productId) ? ProductName(gm, s.productId) : itemId;
                input.packageTier = ItemStacks.TierOf(s);
                input.qualityPercent = BottleStock.QualityPercentOf(s.quality);
                input.count = s.count;
                input.effectId = s.effectId ?? "";
                input.ingredientCount = s.ingredientIds != null ? s.ingredientIds.Count : 0;
                list.Add(input);
            }
            return list;
        }

        // ------------------------------------------------------------------ quick move

        /// <summary>
        /// Quick-move the hotbar stack at <paramref name="hotbarSlot"/> into <paramref name="container"/>
        /// (whole stack when it fits: same-key merge up to itemStackLimit, then free slots; a partial
        /// move leaves the remainder). Returns the pack units moved (0 on refusal) and the feedback line.
        /// </summary>
        public static int QuickMoveHotbarToContainer(GameManager gm, int hotbarSlot, ContainerState container, out string feedback)
        {
            feedback = "";
            if (gm == null || gm.State == null || gm.State.player == null)
            {
                feedback = ContainerScreenFormat.NoRunActive;
                return 0;
            }
            if (container == null)
            {
                feedback = ContainerScreenFormat.NoContainer;
                return 0;
            }
            BalanceConfig cfg = gm.Config;
            List<BottleStock> bottles = gm.State.player.bottles;
            int activeSlots = HotbarSlotCount(cfg, bottles != null ? bottles.Count : 0);
            if (hotbarSlot < 0)
            {
                feedback = ContainerScreenFormat.EmptySlot;
                return 0;
            }
            if (hotbarSlot >= activeSlots)
            {
                feedback = ContainerScreenFormat.LockedSlot;
                return 0;
            }
            if (bottles == null || hotbarSlot >= bottles.Count)
            {
                feedback = ContainerScreenFormat.EmptySlot;
                return 0;
            }
            BottleStock bottle = bottles[hotbarSlot];
            if (bottle == null || bottle.count <= 0 || string.IsNullOrEmpty(bottle.productId))
            {
                feedback = ContainerScreenFormat.EmptySlot;
                return 0;
            }

            int perSlot = PackPerSlot(cfg);
            string tier = PackageRules.BottleTier(bottle);
            ItemStack stack = ItemStacks.Product(bottle.productId, bottle.ingredientIds, "", bottle.qualityPercent / 100f, tier, bottle.count);
            bool sameKeyAtLimit;
            int fit = FreeContainerFit(container, stack, perSlot, out sameKeyAtLimit);
            if (fit <= 0)
            {
                feedback = sameKeyAtLimit ? ContainerScreenFormat.StackFull : ContainerScreenFormat.NoRoom(container.kind);
                return 0;
            }

            ItemStack moved = ItemStacks.Clone(stack);
            moved.count = fit;
            if (!ContainerRules.Add(container, moved, perSlot))
            {
                feedback = ContainerScreenFormat.NoRoom(container.kind);
                return 0;
            }
            bottle.count -= fit;
            if (bottle.count <= 0) bottles.RemoveAt(hotbarSlot);
            RaiseBottles(gm);

            feedback = fit == stack.count
                ? ContainerScreenFormat.Moved(fit, container.kind)
                : ContainerScreenFormat.MovedPartial(fit, stack.count - fit, container.kind);
            return fit;
        }

        /// <summary>
        /// Quick-move pack units from container slot <paramref name="containerSlot"/> into the hotbar
        /// (GameManager.TryAddBottle + ContainerRules.Remove from the container). Partial moves leave
        /// the remainder in the container slot. Returns the pack units moved (0 on refusal) and the feedback line.
        /// </summary>
        public static int QuickMoveContainerToHotbar(GameManager gm, ContainerState container, int containerSlot, out string feedback)
        {
            feedback = "";
            if (gm == null || gm.State == null || gm.State.player == null || gm.Config == null)
            {
                feedback = ContainerScreenFormat.NoRunActive;
                return 0;
            }
            if (container == null)
            {
                feedback = ContainerScreenFormat.NoContainer;
                return 0;
            }
            if (container.stacks == null || containerSlot < 0 || containerSlot >= container.stacks.Count)
            {
                feedback = ContainerScreenFormat.EmptySlot;
                return 0;
            }
            ItemStack stack = container.stacks[containerSlot];
            if (stack == null || stack.count <= 0)
            {
                feedback = ContainerScreenFormat.EmptySlot;
                return 0;
            }
            string productId = !string.IsNullOrEmpty(stack.productId) ? stack.productId : stack.itemId;
            ProductData product = gm.Catalog != null && !string.IsNullOrEmpty(productId) ? gm.Catalog.FindProduct(productId) : null;
            if (product == null)
            {
                feedback = ContainerScreenFormat.CannotCarry;
                return 0;
            }
            int qualityPercent;
            if (!MixCalculator.TryQualityPercent(stack.quality, product, gm.Config, out qualityPercent))
            {
                feedback = ContainerScreenFormat.CannotCarry;
                return 0;
            }

            BalanceConfig cfg = gm.Config;
            string tier = ItemStacks.TierOf(stack);
            List<string> ingredients = BottleStocks.CanonicalIngredients(stack.ingredientIds);
            List<BottleStock> bottles = gm.State.player.bottles;
            int existing = bottles != null ? bottles.Count : 0;
            int perSlot = PackPerSlot(cfg);
            int slots = cfg.hotbarSlots;
            int fit;
            bool sameKeyAtLimit = false;
            if (slots > 0)
            {
                int idx = bottles != null ? BottleStocks.FindIndex(bottles, productId, ingredients, qualityPercent, tier) : -1;
                int mergeFree = idx >= 0 ? Math.Max(0, perSlot - bottles[idx].count) : 0;
                sameKeyAtLimit = idx >= 0 && mergeFree <= 0;
                int freeSlots = Math.Max(0, slots - existing);
                fit = Math.Min(stack.count, mergeFree + freeSlots * perSlot);
            }
            else
            {
                int room = Math.Max(0, gm.BottleCapacity - gm.BottleCount);
                fit = Math.Min(stack.count, room);
            }
            if (fit <= 0)
            {
                feedback = sameKeyAtLimit ? ContainerScreenFormat.StackFull : ContainerScreenFormat.NoRoom("hotbar");
                return 0;
            }

            int originalCount = stack.count;
            BottleStock incoming = new BottleStock(productId, ingredients, qualityPercent, fit);
            incoming.packageTier = tier;
            CoreResult added = gm.TryAddBottle(incoming, -1);
            if (!added.success)
            {
                feedback = ContainerScreenFormat.ClipFeedback(string.IsNullOrEmpty(added.error) ? ContainerScreenFormat.NoRoom("hotbar") : added.error);
                return 0;
            }
            // Remove mutates stack.count when it leaves a remainder, so compare against the count
            // captured before the removal.
            ContainerRules.Remove(container, containerSlot, fit);
            feedback = fit == originalCount
                ? ContainerScreenFormat.Moved(fit, "hotbar")
                : ContainerScreenFormat.MovedPartial(fit, originalCount - fit, "hotbar");
            return fit;
        }

        // ------------------------------------------------------------------ split

        /// <summary>
        /// Splits the hotbar stack at <paramref name="hotbarSlot"/> in half (floor / remainder):
        /// the source slot keeps the remainder and a same-key clone with the floor half is inserted
        /// right after it ("Split into 5 + 5."). Refused on an empty / locked slot, a stack of 1, or
        /// a full hotbar. Returns the pack units moved into the new stack (0 on refusal).
        /// </summary>
        public static int SplitHotbar(GameManager gm, int hotbarSlot, out string feedback)
        {
            feedback = "";
            if (gm == null || gm.State == null || gm.State.player == null)
            {
                feedback = ContainerScreenFormat.NoRunActive;
                return 0;
            }
            BalanceConfig cfg = gm.Config;
            List<BottleStock> bottles = gm.State.player.bottles;
            int activeSlots = HotbarSlotCount(cfg, bottles != null ? bottles.Count : 0);
            if (hotbarSlot < 0)
            {
                feedback = ContainerScreenFormat.EmptySlot;
                return 0;
            }
            if (hotbarSlot >= activeSlots && cfg != null && cfg.hotbarSlots > 0)
            {
                feedback = ContainerScreenFormat.LockedSlot;
                return 0;
            }
            if (bottles == null || hotbarSlot >= bottles.Count)
            {
                feedback = ContainerScreenFormat.EmptySlot;
                return 0;
            }
            BottleStock bottle = bottles[hotbarSlot];
            if (bottle == null || bottle.count < 2)
            {
                feedback = bottle != null && bottle.count == 1 ? ContainerScreenFormat.NothingToSplit : ContainerScreenFormat.EmptySlot;
                return 0;
            }
            if (cfg != null && cfg.hotbarSlots > 0 && bottles.Count >= cfg.hotbarSlots)
            {
                feedback = ContainerScreenFormat.HotbarFullSplit;
                return 0;
            }
            int half = bottle.count / 2;
            int rest = bottle.count - half;
            bottle.count = rest;
            BottleStock clone = new BottleStock(bottle.productId, bottle.ingredientIds, bottle.qualityPercent, half);
            clone.packageTier = PackageRules.BottleTier(bottle);
            bottles.Insert(hotbarSlot + 1, clone);
            RaiseBottles(gm);
            feedback = ContainerScreenFormat.SplitInto(half, rest);
            return half;
        }

        /// <summary>
        /// Splits the container stack at <paramref name="containerSlot"/> in half (floor / remainder):
        /// the source slot keeps the remainder and a same-key clone with the floor half is inserted
        /// right after it in container.stacks. Refused on an empty slot, a stack of 1, or a container
        /// with no free slot. Returns the pack units moved into the new stack (0 on refusal).
        /// </summary>
        public static int SplitContainer(GameManager gm, ContainerState container, int containerSlot, out string feedback)
        {
            feedback = "";
            if (gm == null || gm.State == null || gm.State.player == null)
            {
                feedback = ContainerScreenFormat.NoRunActive;
                return 0;
            }
            if (container == null)
            {
                feedback = ContainerScreenFormat.NoContainer;
                return 0;
            }
            if (container.stacks == null || containerSlot < 0 || containerSlot >= container.stacks.Count)
            {
                feedback = ContainerScreenFormat.EmptySlot;
                return 0;
            }
            ItemStack stack = container.stacks[containerSlot];
            if (stack == null || stack.count < 2)
            {
                feedback = stack != null && stack.count == 1 ? ContainerScreenFormat.NothingToSplit : ContainerScreenFormat.EmptySlot;
                return 0;
            }
            if (container.maxSlots > 0 && container.stacks.Count >= container.maxSlots)
            {
                feedback = ContainerScreenFormat.ContainerFullSplit;
                return 0;
            }
            int half = stack.count / 2;
            int rest = stack.count - half;
            ItemStack clone = ItemStacks.Clone(stack);
            clone.count = half;
            clone.packageTier = ItemStacks.TierOf(clone);
            stack.count = rest;
            container.stacks.Insert(containerSlot + 1, clone);
            feedback = ContainerScreenFormat.SplitInto(half, rest);
            return half;
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>Pack units fit for a container: same-key merge room first, then free slots x itemStackLimit (capped at stack.count).</summary>
        private static int FreeContainerFit(ContainerState container, ItemStack stack, int perSlot, out bool sameKeyAtLimit)
        {
            sameKeyAtLimit = false;
            if (container == null || stack == null || stack.count <= 0) return 0;
            int mergeFree = 0;
            int idx = ContainerRules.Find(container, ItemStacks.StackKey(stack));
            if (idx >= 0 && container.stacks != null && idx < container.stacks.Count && container.stacks[idx] != null)
            {
                mergeFree = Math.Max(0, perSlot - container.stacks[idx].count);
                sameKeyAtLimit = mergeFree <= 0;
            }
            int freeSlots = ContainerRules.FreeSlots(container);
            long room = (long)mergeFree + (long)freeSlots * perSlot;
            if (room <= 0) return 0;
            return room >= stack.count ? stack.count : (int)room;
        }

        private static string ProductName(GameManager gm, string productId)
        {
            if (gm != null && gm.Catalog != null && !string.IsNullOrEmpty(productId))
            {
                ProductData product = gm.Catalog.FindProduct(productId);
                if (product != null) return string.IsNullOrEmpty(product.displayName) ? (product.id ?? "") : product.displayName;
            }
            return productId ?? "";
        }

        /// <summary>Raises OnBottlesChanged with the same carried / crate totals GameManager uses (after a direct hotbar list edit).</summary>
        private static void RaiseBottles(GameManager gm)
        {
            if (gm == null || gm.State == null) return;
            int carried = gm.BottleCount;
            int crate = 0;
            if (gm.State.cities != null)
            {
                for (int i = 0; i < gm.State.cities.Count; i++)
                {
                    CityState city = gm.State.cities[i];
                    if (city != null) crate += gm.CrateBottleCount(city.cityId);
                }
            }
            GameEvents.RaiseBottlesChanged(carried, crate);
        }
    }
}
