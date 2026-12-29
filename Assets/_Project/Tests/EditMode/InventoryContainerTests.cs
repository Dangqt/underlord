using System;
using System.Collections.Generic;
using NUnit.Framework;
using Underlord.Core;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// Wave D (schemaVersion 9) — tight physical inventory: strict stack keys, packaging tiers
    /// (loose / baggie / jar / brick), the hotbar bridge over PlayerProgress.bottles (8 slots x
    /// 20 pack units), world-bound ContainerState + ContainerRules, the stash ↔ container bridge,
    /// packaging / unpacking, dealer pouch sales and the v9 save contract.
    /// </summary>
    [TestFixture]
    public class InventoryContainerTests
    {
        private const string GrowSite = "ashford_grow_fx";
        private const string PressSite = "ashford_press_fx";

        private BalanceConfig _cfg;
        private WorldCatalog _catalog;

        [SetUp]
        public void SetUp()
        {
            GameEvents.Reset();
            _cfg = Slice.NewConfig();
            _cfg.rivalExpansionBaseChancePerMille = 0;
            _cfg.undercoverChancePerMille = 0;
            _cfg.staffDealerRobbedChancePerMille = 0;
            _cfg.staffDealerArrestedChancePerMille = 0;
            _cfg.clockLockHour = 0;
            _cfg.wakeHour = 0;
            _catalog = BuildCatalog();
        }

        [TearDown]
        public void TearDown()
        {
            GameEvents.Reset();
        }

        private static WorldCatalog BuildCatalog()
        {
            WorldCatalog c = Slice.BuildCatalog();
            c.products.Add(new ProductData { id = "herb", displayName = "Heartland Green", baseCost = 8, baseValue = 24, maxIngredients = 2, harvestQuality = true, lineId = "bud", scheme = Underlord.Core.Minigames.MoneyScheme.Bud });
            c.products.Add(new ProductData { id = "chips", displayName = "House Chips", baseCost = 8, baseValue = 32, maxIngredients = 3, scheme = Underlord.Core.Minigames.MoneyScheme.Gambling });
            c.businesses.Add(new BusinessData { id = "grow_fx", displayName = "Back-Room Grow", kind = "grow_fx", askPrice = 220, scheme = Underlord.Core.Minigames.MoneyScheme.Bud, hasLab = true, lineId = "bud" });
            c.businesses.Add(new BusinessData { id = "press_fx", displayName = "Press Room", kind = "press_fx", askPrice = 460, scheme = Underlord.Core.Minigames.MoneyScheme.Contraband, lineId = "block" });
            c.sites.Add(new BusinessSiteData { siteId = GrowSite, cityId = Slice.Ashford, kind = "grow_fx", incomePerTick = 14, integrityMax = 100, isHQ = false, sceneBindingId = GrowSite });
            c.FindCity(Slice.Ashford).businessSites.Add(GrowSite);
            c.sites.Add(new BusinessSiteData { siteId = PressSite, cityId = Slice.Ashford, kind = "press_fx", incomePerTick = 12, integrityMax = 100, isHQ = false, sceneBindingId = PressSite });
            c.FindCity(Slice.Ashford).businessSites.Add(PressSite);
            return c;
        }

        private GameManager NewGame(BalanceConfig cfg = null)
        {
            GameManager gm = new GameManager(cfg ?? _cfg, _catalog);
            gm.NewGame();
            return gm;
        }

        private GameManager Owned(BalanceConfig cfg = null)
        {
            GameManager gm = NewGame(cfg);
            Assert.IsTrue(gm.TryBuyBusiness(GrowSite, 0).success);
            Assert.IsTrue(gm.TryBuyBusiness(PressSite, 0).success);
            return gm;
        }

        private static ItemStack Stack(string productId, string tier, int count, float quality = 1f, string effectId = "", string[] ingredients = null)
        {
            return ItemStacks.Product(productId, ingredients, effectId, quality, tier, count);
        }

        private static int CountLog(GameManager gm, string type)
        {
            int n = 0;
            for (int i = 0; i < gm.State.log.Count; i++) if (gm.State.log[i].type == type) n++;
            return n;
        }

        private static void FillHotbarWithDistinctKeys(GameManager gm, int count)
        {
            gm.State.player.bottles.Clear();
            for (int i = 0; i < count; i++)
            {
                BottleStock s = new BottleStock(Slice.ProductBourbon, new[] { "hot_sauce" }, 100, 1);
                s.packageTier = PackageTiers.Baggie;
                // Distinct recipe keys via ingredient combos is limited; use quality percents for distinct keys.
                s.qualityPercent = 40 + i;
                gm.State.player.bottles.Add(s);
            }
        }

        // ------------------------------------------------------------------ tiers / stack keys

        [Test]
        public void Packages_UnitsPerPack_AndTierOrdinals()
        {
            Assert.AreEqual(1, Packages.UnitsPerPack(PackageTiers.Loose));
            Assert.AreEqual(1, Packages.UnitsPerPack(PackageTiers.Baggie));
            Assert.AreEqual(5, Packages.UnitsPerPack(PackageTiers.Jar));
            Assert.AreEqual(20, Packages.UnitsPerPack(PackageTiers.Brick));
            Assert.AreEqual(1, Packages.UnitsPerPack("unknown"));
            Assert.AreEqual(0, Packages.TierIndex(PackageTiers.Loose));
            Assert.AreEqual(1, Packages.TierIndex(PackageTiers.Baggie));
            Assert.AreEqual(2, Packages.TierIndex(PackageTiers.Jar));
            Assert.AreEqual(3, Packages.TierIndex(PackageTiers.Brick));
            for (int i = 0; i < 4; i++) Assert.AreEqual(i, Packages.TierIndex(Packages.TierOf(i)));
            Assert.IsTrue(PackageTiers.IsKnown("loose") && PackageTiers.IsKnown("baggie") && PackageTiers.IsKnown("jar") && PackageTiers.IsKnown("brick"));
            Assert.IsFalse(PackageTiers.IsKnown("crate"));
            Assert.IsFalse(PackageTiers.IsKnown(""));
            Assert.IsFalse(PackageTiers.IsKnown(null));
        }

        [Test]
        public void ItemStack_StackKey_IsStrictAcrossProductRecipeEffectQualityTier()
        {
            ItemStack a = Stack("bourbon", PackageTiers.Loose, 1, 1.0f, "big_head", new[] { "hot_sauce" });
            ItemStack same = Stack("bourbon", PackageTiers.Loose, 9, 1.0f, "big_head", new[] { "hot_sauce" });
            Assert.AreEqual(ItemStacks.StackKey(a), ItemStacks.StackKey(same), "same product/recipe/effect/quality/tier -> same key (count ignored)");
            Assert.AreNotEqual(ItemStacks.StackKey(a), ItemStacks.StackKey(Stack("chips", PackageTiers.Loose, 1, 1.0f, "big_head", new[] { "hot_sauce" })), "different product");
            Assert.AreNotEqual(ItemStacks.StackKey(a), ItemStacks.StackKey(Stack("bourbon", PackageTiers.Loose, 1, 1.0f, "big_head", new[] { "pickle_juice" })), "different recipe");
            Assert.AreNotEqual(ItemStacks.StackKey(a), ItemStacks.StackKey(Stack("bourbon", PackageTiers.Loose, 1, 1.0f, "hoppy", new[] { "hot_sauce" })), "different resolved effect");
            Assert.AreNotEqual(ItemStacks.StackKey(a), ItemStacks.StackKey(Stack("bourbon", PackageTiers.Loose, 1, 1.1f, "big_head", new[] { "hot_sauce" })), "different quality");
            Assert.AreNotEqual(ItemStacks.StackKey(a), ItemStacks.StackKey(Stack("bourbon", PackageTiers.Jar, 1, 1.0f, "big_head", new[] { "hot_sauce" })), "different packaging tier");
            // Recipe order is part of the key (mixing is order-sensitive: [a, b] != [b, a]); quality is compared at 2 decimals.
            ItemStack ordered = Stack("bourbon", PackageTiers.Loose, 1, 1.0f, "big_head", new[] { "pickle_juice", "hot_sauce" });
            ItemStack reordered = Stack("bourbon", PackageTiers.Loose, 1, 1.0f, "big_head", new[] { "hot_sauce", "pickle_juice" });
            Assert.AreNotEqual(ItemStacks.StackKey(ordered), ItemStacks.StackKey(reordered), "ingredient order changes the stack key");
            Assert.IsTrue(ItemStacks.StackKey(ordered).Contains("|pickle_juice,hot_sauce|"), ItemStacks.StackKey(ordered));
            ItemStack sameOrder = Stack("bourbon", PackageTiers.Loose, 1, 1.0f, "big_head", new[] { "pickle_juice", "hot_sauce" });
            Assert.AreEqual(ItemStacks.StackKey(ordered), ItemStacks.StackKey(sameOrder), "same order -> same key (count ignored)");
            ItemStack q1 = Stack("bourbon", PackageTiers.Loose, 1, 0.801f);
            ItemStack q2 = Stack("bourbon", PackageTiers.Loose, 1, 0.804f);
            ItemStack q3 = Stack("bourbon", PackageTiers.Loose, 1, 0.81f);
            Assert.AreEqual(ItemStacks.StackKey(q1), ItemStacks.StackKey(q2), "quality 2dp band 0.80 == 0.80");
            Assert.AreNotEqual(ItemStacks.StackKey(q1), ItemStacks.StackKey(q3), "0.80 vs 0.81 never merge");
            Assert.IsTrue(ItemStacks.StackKey(q1).Contains("|0.80|loose"), ItemStacks.StackKey(q1));
        }

        [Test]
        public void ItemStack_Units_CountTimesUnitsPerPack()
        {
            Assert.AreEqual(15, ItemStacks.Units(Stack("herb", PackageTiers.Jar, 3)));
            Assert.AreEqual(40, ItemStacks.Units(Stack("herb", PackageTiers.Brick, 2)));
            Assert.AreEqual(7, ItemStacks.Units(Stack("herb", PackageTiers.Loose, 7)));
            Assert.AreEqual(3, ItemStacks.Units(Stack("herb", PackageTiers.Baggie, 3)));
            Assert.AreEqual(0, ItemStacks.Units(null));
            ItemStack s = Stack("herb", PackageTiers.Jar, 2);
            Assert.AreEqual(10, s.Units());
        }

        [Test]
        public void ItemStacks_CanonicalIngredients_KeepsOrderAndDropsEmpty()
        {
            // Order-sensitive mixing: the helper drops null/empty ids but PRESERVES addition order
            // (it no longer sorts; the canonical recipe is the stored pour order).
            List<string> ids = ItemStacks.CanonicalIngredients(new[] { "pickle_juice", "", "hot_sauce", null, "pickle_juice" });
            Assert.AreEqual(3, ids.Count);
            Assert.AreEqual("pickle_juice", ids[0]);
            Assert.AreEqual("hot_sauce", ids[1]);
            Assert.AreEqual("pickle_juice", ids[2], "duplicates kept");
            Assert.AreEqual(0, ItemStacks.CanonicalIngredients(null).Count);

            List<string> bottles = BottleStocks.CanonicalIngredients(new[] { "pickle_juice", "", "hot_sauce", null, "pickle_juice" });
            Assert.AreEqual("pickle_juice", bottles[0], "BottleStocks helper preserves addition order too");
            Assert.AreEqual("hot_sauce", bottles[1]);
            Assert.AreEqual("pickle_juice", bottles[2]);
        }

        [Test]
        public void ItemStacks_Product_SetsItemIdToProductId_AndCloneIsDeep()
        {
            ItemStack s = ItemStacks.Product("herb", new[] { "hot_sauce" }, "big_head", 1.05f, PackageTiers.Jar, 2);
            Assert.AreEqual("herb", s.productId);
            Assert.AreEqual("herb", s.itemId);
            Assert.AreEqual("big_head", s.effectId);
            Assert.AreEqual(PackageTiers.Jar, s.packageTier);
            ItemStack clone = ItemStacks.Clone(s);
            Assert.AreEqual(ItemStacks.StackKey(s), ItemStacks.StackKey(clone));
            clone.count = 9;
            clone.ingredientIds.Add("pickle_juice");
            Assert.AreEqual(2, s.count, "clone is independent");
            Assert.AreEqual(1, s.ingredientIds.Count);
        }

        // ------------------------------------------------------------------ ContainerRules

        [Test]
        public void Container_Add_MergesSameKeyUpToStackLimit_ThenOpensNewSlots()
        {
            ContainerState c = new ContainerState { id = "c1", kind = ContainerKinds.Rack, maxSlots = 3 };
            Assert.IsTrue(ContainerRules.Add(c, Stack("herb", PackageTiers.Loose, 15), 20));
            Assert.IsTrue(ContainerRules.Add(c, Stack("herb", PackageTiers.Loose, 10), 20));
            Assert.AreEqual(2, c.stacks.Count, "20 + 5 across two slots");
            Assert.AreEqual(20, c.stacks[0].count);
            Assert.AreEqual(5, c.stacks[1].count);
            Assert.AreEqual(25, ContainerRules.CountUnits(c, "herb"));
            Assert.AreEqual(25, ContainerRules.CountUnits(c, null), "null itemId counts every item");
            Assert.AreEqual(2, ContainerRules.TotalSlotsUsed(c));
            Assert.AreEqual(1, ContainerRules.FreeSlots(c));
            Assert.AreEqual(0, ContainerRules.Find(c, ItemStacks.StackKey(Stack("herb", PackageTiers.Loose, 1))), "Find returns the first same-key stack");
            Assert.AreEqual(-1, ContainerRules.Find(c, ItemStacks.StackKey(Stack("herb", PackageTiers.Jar, 1))));
        }

        [Test]
        public void Container_Add_RefusesOverflowAtomically()
        {
            ContainerState c = new ContainerState { id = "c1", kind = ContainerKinds.Dealer, maxSlots = 1 };
            Assert.IsTrue(ContainerRules.Add(c, Stack("herb", PackageTiers.Loose, 15), 20));
            Assert.IsFalse(ContainerRules.CanAdd(c, Stack("herb", PackageTiers.Loose, 10, 1f, "", new[] { "hot_sauce" }), 20), "new key needs a second slot");
            Assert.IsFalse(ContainerRules.Add(c, Stack("herb", PackageTiers.Loose, 10), 20), "15 + 10 > one slot of 20");
            Assert.AreEqual(1, c.stacks.Count);
            Assert.AreEqual(15, c.stacks[0].count, "failed add changed nothing");
            Assert.IsTrue(ContainerRules.Add(c, Stack("herb", PackageTiers.Loose, 5), 20), "exactly fills the slot");
            Assert.AreEqual(20, c.stacks[0].count);
            Assert.IsFalse(ContainerRules.Add(c, Stack("herb", PackageTiers.Loose, 1), 20), "full");
            Assert.AreEqual(0, ContainerRules.FreeSlots(c));
        }

        [Test]
        public void Container_Add_DifferentKeysNeverMerge_DifferentQualitiesOwnSlots()
        {
            ContainerState c = new ContainerState { id = "c1", kind = ContainerKinds.Safe, maxSlots = 4 };
            Assert.IsTrue(ContainerRules.Add(c, Stack("herb", PackageTiers.Loose, 5, 1.0f), 20));
            Assert.IsTrue(ContainerRules.Add(c, Stack("herb", PackageTiers.Loose, 5, 1.05f), 20));
            Assert.IsTrue(ContainerRules.Add(c, Stack("herb", PackageTiers.Jar, 5, 1.0f), 20));
            Assert.AreEqual(3, c.stacks.Count, "quality and tier are part of the key");
            Assert.AreEqual(35, ContainerRules.CountUnits(c, "herb"), "5 loose + 5 loose (other quality) + 5 jar packs x 5 units = 35");
        }

        [Test]
        public void Container_Remove_PartialAndFull_DropsEmptyStack()
        {
            ContainerState c = new ContainerState { id = "c1", kind = ContainerKinds.Trunk, maxSlots = 2 };
            ContainerRules.Add(c, Stack("herb", PackageTiers.Jar, 5), 20);
            Assert.AreEqual(3, ContainerRules.Remove(c, 0, 3));
            Assert.AreEqual(2, c.stacks[0].count);
            Assert.AreEqual(2, ContainerRules.Remove(c, 0, 99), "removes what is left");
            Assert.AreEqual(0, c.stacks.Count, "empty stack dropped");
            Assert.AreEqual(0, ContainerRules.Remove(c, 0, 1), "invalid slot");
            Assert.AreEqual(0, ContainerRules.Remove(c, 0, 0));
        }

        [Test]
        public void Container_Move_ConservesUnits_AndRefusesFullTarget()
        {
            ContainerState src = new ContainerState { id = "a", kind = ContainerKinds.Pallet, maxSlots = 2 };
            ContainerState dst = new ContainerState { id = "b", kind = ContainerKinds.Rack, maxSlots = 1 };
            ContainerRules.Add(src, Stack("herb", PackageTiers.Loose, 8), 20);
            Assert.IsTrue(ContainerRules.Move(src, dst, 0, 5));
            Assert.AreEqual(3, src.stacks[0].count);
            Assert.AreEqual(5, dst.stacks[0].count);
            Assert.AreEqual(8, ContainerRules.CountUnits(src, "herb") + ContainerRules.CountUnits(dst, "herb"), "units conserved");
            ContainerRules.Add(dst, Stack("herb", PackageTiers.Loose, 15), 20);
            Assert.AreEqual(20, dst.stacks[0].count, "dst now full (1 slot x 20)");
            Assert.IsFalse(ContainerRules.Move(src, dst, 0, 3), "full target refuses atomically");
            Assert.AreEqual(3, src.stacks[0].count, "source untouched on failure");
            Assert.IsFalse(ContainerRules.Move(src, dst, 7, 1), "bad slot");
            Assert.IsFalse(ContainerRules.Move(src, dst, 0, 3), "dst is at 20 (one slot x 20): refuses");
            Assert.AreEqual(3, src.stacks[0].count, "source untouched by the refused move");
        }

        [Test]
        public void Container_Compact_MergesDuplicateKeys_DropsEmpty()
        {
            ContainerState c = new ContainerState { id = "c1", kind = ContainerKinds.Rack, maxSlots = 4 };
            c.stacks.Add(Stack("herb", PackageTiers.Loose, 7));
            c.stacks.Add(null);
            c.stacks.Add(Stack("herb", PackageTiers.Loose, 8));
            c.stacks.Add(Stack("herb", PackageTiers.Loose, 0));
            c.stacks.Add(Stack("chips", PackageTiers.Loose, 3));
            ContainerRules.Compact(c, 20);
            Assert.AreEqual(2, c.stacks.Count);
            Assert.AreEqual("herb", c.stacks[0].productId);
            Assert.AreEqual(15, c.stacks[0].count, "7 + 8 merged");
            Assert.AreEqual("chips", c.stacks[1].productId);
        }

        [Test]
        public void Container_SlotDefaults_ByKindAndRackTiers()
        {
            Assert.AreEqual(12, ContainerRules.SlotsFor(ContainerKinds.Rack, _cfg), "rack default = medium 12");
            Assert.AreEqual(8, ContainerRules.SlotsFor(ContainerKinds.Safe, _cfg));
            Assert.AreEqual(16, ContainerRules.SlotsFor(ContainerKinds.Trunk, _cfg));
            Assert.AreEqual(5, ContainerRules.SlotsFor(ContainerKinds.Dealer, _cfg));
            Assert.AreEqual(20, ContainerRules.SlotsFor(ContainerKinds.Pallet, _cfg));
            Assert.AreEqual(0, ContainerRules.SlotsFor(ContainerKinds.Hotbar, _cfg));
            Assert.AreEqual(0, ContainerRules.SlotsFor("nope", _cfg));
            Assert.AreEqual(6, ContainerRules.RackSlots(1, _cfg));
            Assert.AreEqual(12, ContainerRules.RackSlots(2, _cfg));
            Assert.AreEqual(20, ContainerRules.RackSlots(3, _cfg));
            Assert.IsTrue(ContainerKinds.IsKnown(ContainerKinds.Hotbar) && ContainerKinds.IsKnown(ContainerKinds.Crate));
            Assert.IsFalse(ContainerKinds.IsStored(ContainerKinds.Hotbar));
            Assert.IsFalse(ContainerKinds.IsStored(ContainerKinds.Crate));
            Assert.IsTrue(ContainerKinds.IsStored(ContainerKinds.Dealer));
        }

        [Test]
        public void Container_ConsumeUnits_BreaksPartialJarIntoLoose()
        {
            ContainerState c = new ContainerState { id = "c1", kind = ContainerKinds.Dealer, maxSlots = 5 };
            Assert.IsTrue(ContainerRules.Add(c, Stack("herb", PackageTiers.Jar, 2), 20), "2 jar packs = 10 units");
            int taken;
            Assert.AreEqual(3, ContainerRules.ConsumeUnits(c, "herb", 3, 20, out taken));
            Assert.AreEqual(3, taken);
            Assert.AreEqual(7, ContainerRules.CountUnits(c, "herb"), "10 - 3 = 7 units left");
            Assert.IsTrue(ContainerRules.Add(c, Stack("herb", PackageTiers.Loose, 0), 20) == false, "zero count add is refused");
            int jarPacks = 0, loosePacks = 0;
            for (int i = 0; i < c.stacks.Count; i++)
            {
                if (c.stacks[i].packageTier == PackageTiers.Jar) jarPacks += c.stacks[i].count;
                if (c.stacks[i].packageTier == PackageTiers.Loose) loosePacks += c.stacks[i].count;
            }
            Assert.AreEqual(1, jarPacks, "one jar opened");
            Assert.AreEqual(2, loosePacks, "the leftover 2 units came back loose");
            Assert.AreEqual(7, ContainerRules.ConsumeUnits(c, "herb", 8, 20, out taken), "takes everything that is left (7 of 8)");
            Assert.AreEqual(7, taken);
            Assert.AreEqual(0, c.stacks.Count, "drained");
            Assert.AreEqual(0, ContainerRules.ConsumeUnits(c, "herb", 1, 20, out taken));
        }

        [Test]
        public void Container_ConsumeUnits_WholeBricksThenPartial()
        {
            ContainerState c = new ContainerState { id = "c1", kind = ContainerKinds.Dealer, maxSlots = 5 };
            Assert.IsTrue(ContainerRules.Add(c, Stack("herb", PackageTiers.Brick, 2), 20), "40 units");
            Assert.IsTrue(ContainerRules.Add(c, Stack("herb", PackageTiers.Loose, 3), 20), "3 loose units");
            int taken;
            Assert.AreEqual(25, ContainerRules.ConsumeUnits(c, "herb", 25, 20, out taken));
            Assert.AreEqual(18, ContainerRules.CountUnits(c, "herb"), "43 - 25 = 18 units");
            // One whole brick (20), then one brick opened for 5 -> 15 loose merged with the 3 loose.
            int loose = 0;
            for (int i = 0; i < c.stacks.Count; i++) if (c.stacks[i].packageTier == PackageTiers.Loose) loose += c.stacks[i].count;
            Assert.AreEqual(18, loose, "3 loose + 15 leftover loose merged into one slot (<= 20)");
            Assert.AreEqual(1, c.stacks.Count, "the last brick was opened; only the loose slot remains");
        }

        // ------------------------------------------------------------------ hotbar bridge

        [Test]
        public void Hotbar_StackLimit20_NewKeyNewSlot_And8SlotRefusal()
        {
            GameManager gm = NewGame();
            Assert.AreEqual(160, gm.BottleCapacity, "hotbarSlots 8 x itemStackLimit 20");
            for (int i = 0; i < 20; i++) Assert.IsTrue(gm.AddBottle(Slice.ProductBourbon, 1.0f).success);
            Assert.AreEqual(1, gm.Bottles.Count, "20 identical loose bottles = one slot");
            Assert.IsTrue(gm.AddBottle(Slice.ProductBourbon, 1.0f).success);
            Assert.AreEqual(2, gm.Bottles.Count, "the 21st opens a second slot");
            Assert.AreEqual(1, gm.Bottles[1].count);
            // 6 more distinct keys -> 8 slots, then a brand new key is refused.
            for (int i = 0; i < 6; i++) Assert.IsTrue(gm.AddProductUnits("herb", 0.90f + i * 0.02f, null, 1).success, "harvest quality " + i);
            Assert.AreEqual(8, gm.Bottles.Count);
            CoreResult full = gm.AddProductUnits("chips", 1.0f, null, 1);
            Assert.IsFalse(full.success);
            Assert.IsTrue(full.error.Contains("hotbar slots full (8)"), full.error);
            Assert.AreEqual(8, gm.Bottles.Count, "refused atomically");
            Assert.AreEqual(0, gm.BottleCountOf("chips", 1.0f));
        }

        [Test]
        public void Hotbar_DifferentRecipesNeverMerge_DifferentOrderNeverMerges()
        {
            GameManager gm = NewGame();
            Assert.IsTrue(gm.AddBottle(new MixedBatch(Slice.ProductBourbon, new[] { "hot_sauce" }, 1.0f)).success);
            Assert.IsTrue(gm.AddBottle(new MixedBatch(Slice.ProductBourbon, new[] { "pickle_juice" }, 1.0f)).success);
            Assert.AreEqual(2, gm.Bottles.Count, "different recipes own slots");
            Assert.IsTrue(gm.AddBottle(Slice.ProductBourbon, 1.0f).success);
            Assert.AreEqual(3, gm.Bottles.Count, "the plain base is its own recipe too");
            // Same recipe (same order) -> merges into the existing stack.
            Assert.IsTrue(gm.AddBottle(new MixedBatch(Slice.ProductBourbon, new[] { "hot_sauce" }, 1.0f)).success);
            Assert.AreEqual(3, gm.Bottles.Count);
            Assert.AreEqual(2, gm.Bottles[0].count);
            // Order-sensitive mixing: [hot_sauce, pickle_juice] and [pickle_juice, hot_sauce] are two recipes.
            Assert.IsTrue(gm.AddProductUnits("herb", 1.0f, new[] { "hot_sauce", "pickle_juice" }, 1).success);
            Assert.IsTrue(gm.AddProductUnits("herb", 1.0f, new[] { "pickle_juice", "hot_sauce" }, 1).success);
            Assert.AreEqual(5, gm.Bottles.Count, "reversed ingredient order opens its own slot");
            Assert.AreEqual(1, gm.Bottles[3].count);
            Assert.AreEqual(1, gm.Bottles[4].count);
            Assert.IsTrue(gm.AddProductUnits("herb", 1.0f, new[] { "hot_sauce", "pickle_juice" }, 1).success);
            Assert.AreEqual(2, gm.Bottles[3].count, "same order merges");
        }

        [Test]
        public void Hotbar_TryAddBottle_ExplicitMaxCount_CapsPackUnitsAtomically()
        {
            GameManager gm = NewGame();
            CoreResult tooMany = gm.TryAddBottle(new BottleStock(Slice.ProductBourbon, 100, 30), 25);
            Assert.IsFalse(tooMany.success);
            Assert.IsTrue(tooMany.error.Contains("bottle capacity reached (25)"), tooMany.error);
            Assert.AreEqual(0, gm.Bottles.Count, "atomic");
            Assert.IsTrue(gm.TryAddBottle(new BottleStock(Slice.ProductBourbon, 100, 25), 25).success);
            Assert.AreEqual(2, gm.Bottles.Count, "25 packs -> 20 + 5");
            Assert.AreEqual(25, gm.BottleCount);
            Assert.IsFalse(gm.TryAddBottle(Slice.ProductBourbon, 1.05f, 25).success, "explicit cap reached");
        }

        [Test]
        public void Hotbar_LegacySlotLessMode_UsesPlayerBottleCap()
        {
            BalanceConfig cfg = _cfg.Clone();
            cfg.hotbarSlots = 0; // legacy mode
            GameManager gm = NewGame(cfg);
            Assert.AreEqual(12, gm.BottleCapacity, "falls back to playerBottleCap 12");
            for (int i = 0; i < 12; i++) Assert.IsTrue(gm.AddBottle(Slice.ProductBourbon, 1.0f).success);
            Assert.AreEqual(1, gm.Bottles.Count, "slot-less mode merges without a per-slot cap");
            Assert.IsFalse(gm.AddBottle(Slice.ProductBourbon, 1.0f).success, "legacy pack cap 12 reached");
        }

        [Test]
        public void Hotbar_TryTakeBottle_KeepsTier_AndCountUnitsCountsTiers()
        {
            GameManager gm = NewGame();
            BottleStock jar = new BottleStock(Slice.ProductBourbon, 100, 2);
            jar.packageTier = PackageTiers.Jar;
            Assert.IsTrue(gm.AddBottle(jar).success, "a jar-tier stack can be added to the hotbar");
            BottleStock taken;
            Assert.IsTrue(gm.TryTakeBottle(out taken).success);
            Assert.AreEqual(PackageTiers.Jar, taken.packageTier, "tier survives the take");
            Assert.AreEqual(1, taken.count);
            Assert.AreEqual(1, gm.BottleCount, "pack count is 1 (one jar pack)");
            Assert.AreEqual(5, BottleStocks.CountUnits(gm.State.player.bottles, Slice.ProductBourbon), "5 units in the jar pack");
            Assert.AreEqual(0, gm.BottleCountOf(Slice.ProductBourbon, 1.0f), "BottleCountOf counts loose bottles only");
            Assert.IsTrue(gm.AddBottle(Slice.ProductBourbon, 1.0f).success, "a loose bottle is a separate key");
            Assert.AreEqual(2, gm.Bottles.Count);
            Assert.AreEqual(6, BottleStocks.CountUnits(gm.State.player.bottles, Slice.ProductBourbon), "5 jar units + 1 loose");
        }

        [Test]
        public void Hotbar_StrictKeys_QualityAndTierNeverMerge()
        {
            GameManager gm = NewGame();
            Assert.IsTrue(gm.AddBottle(Slice.ProductBourbon, 1.0f).success);
            Assert.IsTrue(gm.AddBottle(Slice.ProductBourbon, 0.8f).success);
            Assert.IsTrue(gm.AddBottle(Slice.ProductBourbon, 1.2f).success);
            Assert.AreEqual(3, gm.Bottles.Count, "shake quality is part of the key");
            BottleStock baggie = new BottleStock(Slice.ProductBourbon, 100, 1);
            baggie.packageTier = PackageTiers.Baggie;
            Assert.IsTrue(gm.AddBottle(baggie).success);
            Assert.AreEqual(4, gm.Bottles.Count, "tier is part of the key");
        }

        // ------------------------------------------------------------------ stash bridge

        [Test]
        public void StashBridge_CreateMakesMirrorContainer_AndDepositWithdrawSync()
        {
            GameManager gm = NewGame();
            string roomId, trunkId, warehouseId;
            Assert.IsTrue(gm.TryCreateStash(Slice.Ashford, StashKinds.Room, out roomId).success);
            Assert.IsTrue(gm.TryCreateStash(Slice.Ashford, StashKinds.Trunk, out trunkId).success);
            Assert.IsTrue(gm.TryCreateStash(Slice.Ashford, StashKinds.Warehouse, out warehouseId).success);
            StashState room = gm.FindStash(roomId);
            Assert.AreEqual("container_01", room.containerId);
            ContainerState mirror = gm.FindContainer(room.containerId);
            Assert.IsNotNull(mirror);
            Assert.AreEqual(ContainerKinds.Rack, mirror.kind);
            Assert.AreEqual(1, mirror.maxSlots, "room capacity 12 -> 1 slot of 20 units");
            Assert.AreEqual(Slice.Ashford, mirror.cityId);
            Assert.AreEqual(ContainerKinds.Trunk, gm.FindContainer(gm.FindStash(trunkId).containerId).kind);
            Assert.AreEqual(2, gm.FindContainer(gm.FindStash(trunkId).containerId).maxSlots, "trunk capacity 40 -> 2 slots");
            Assert.AreEqual(ContainerKinds.Rack, gm.FindContainer(gm.FindStash(warehouseId).containerId).kind);
            Assert.AreEqual(10, gm.FindContainer(gm.FindStash(warehouseId).containerId).maxSlots, "warehouse capacity 200 -> 10 slots");

            CityState ash = gm.State.FindCity(Slice.Ashford);
            BottleStocks.Add(ash.crate, "herb", 100, 6);
            Assert.IsTrue(gm.TryDepositStash(roomId, "herb", 6).success);
            Assert.AreEqual(6, room.count);
            Assert.AreEqual(6, ContainerRules.CountUnits(mirror, "herb"), "mirror synced on deposit");
            Assert.IsTrue(gm.TryWithdrawStash(roomId, "herb", 2).success);
            Assert.AreEqual(4, room.count);
            Assert.AreEqual(4, ContainerRules.CountUnits(mirror, "herb"), "mirror synced on withdraw");
            Assert.AreEqual(2, StashRules.UnitsOf(ash.crate, "herb"));
        }

        [Test]
        public void StashBridge_FailedDepositLeavesMirrorUntouched()
        {
            GameManager gm = NewGame();
            string roomId;
            gm.TryCreateStash(Slice.Ashford, StashKinds.Room, out roomId);
            StashState room = gm.FindStash(roomId);
            ContainerState mirror = gm.FindContainer(room.containerId);
            Assert.IsFalse(gm.TryDepositStash(roomId, "herb", 3).success, "crate is empty");
            Assert.AreEqual(0, room.count);
            Assert.AreEqual(0, mirror.stacks.Count);
        }

        // ------------------------------------------------------------------ packaging

        [Test]
        public void Pack_Baggie_IsFreeOneToOne_AndKeepsUnits()
        {
            GameManager gm = NewGame();
            for (int i = 0; i < 3; i++) Assert.IsTrue(gm.AddBottle(Slice.ProductBourbon, 1.0f).success);
            Assert.IsTrue(gm.TryPack(Slice.ProductBourbon, PackageTiers.Baggie).success, "baggies need no gate");
            Assert.AreEqual(1, gm.Bottles.Count);
            Assert.AreEqual(PackageTiers.Baggie, gm.Bottles[0].packageTier);
            Assert.AreEqual(3, gm.Bottles[0].count, "1 loose -> 1 baggie (3 packs)");
            Assert.AreEqual(3, BottleStocks.CountUnits(gm.State.player.bottles, Slice.ProductBourbon), "units conserved");
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.Packed));
            Assert.IsFalse(gm.TryPack(Slice.ProductBourbon, PackageTiers.Baggie).success, "no loose product left to pack");
        }

        [Test]
        public void Pack_Jar_NeedsCityLabLevel_AndConverts5Loose()
        {
            GameManager gm = Owned();
            for (int i = 0; i < 5; i++) Assert.IsTrue(gm.AddBottle(Slice.ProductBourbon, 1.0f).success);
            CoreResult gated = gm.TryPack(Slice.ProductBourbon, PackageTiers.Jar);
            Assert.IsFalse(gated.success, "labLevel 0 cannot pack jars");
            Assert.IsTrue(gated.error.Contains("packing a jar needs a lab (labLevel 1+)"), gated.error);
            Assert.AreEqual(PackageTiers.Loose, gm.Bottles[0].packageTier, "failed pack changes nothing");
            gm.State.FindBusiness(GrowSite, out CityState ash).labLevel = 1;
            Assert.IsTrue(gm.TryPack(Slice.ProductBourbon, PackageTiers.Jar).success);
            Assert.AreEqual(1, gm.Bottles.Count);
            Assert.AreEqual(PackageTiers.Jar, gm.Bottles[0].packageTier);
            Assert.AreEqual(1, gm.Bottles[0].count, "5 loose -> 1 jar pack");
            Assert.AreEqual(5, BottleStocks.CountUnits(gm.State.player.bottles, Slice.ProductBourbon), "units conserved");
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.Packed));
            Assert.IsFalse(gm.TryPack(Slice.ProductBourbon, PackageTiers.Jar).success, "no loose units left");
        }

        [Test]
        public void Pack_Jar_NeedsFiveLooseInOneStack()
        {
            GameManager gm = Owned();
            gm.State.FindBusiness(GrowSite, out CityState ash).labLevel = 1;
            for (int i = 0; i < 4; i++) Assert.IsTrue(gm.AddBottle(Slice.ProductBourbon, 1.0f).success);
            CoreResult r = gm.TryPack(Slice.ProductBourbon, PackageTiers.Jar);
            Assert.IsFalse(r.success);
            Assert.IsTrue(r.error.Contains("not enough loose 'bourbon' to pack a jar (need 5)"), r.error);
            Assert.AreEqual(4, gm.BottleCount);
        }

        [Test]
        public void Pack_Brick_NeedsBlockPress_AndConverts20Loose()
        {
            GameManager gm = NewGame();
            for (int i = 0; i < 20; i++) Assert.IsTrue(gm.AddBottle(Slice.ProductBourbon, 1.0f).success);
            CoreResult gated = gm.TryPack(Slice.ProductBourbon, PackageTiers.Brick);
            Assert.IsFalse(gated.success);
            Assert.IsTrue(gated.error.Contains("packing a brick needs a block press"), gated.error);
            Assert.AreEqual(1, gm.Bottles.Count);
            Assert.AreEqual(20, gm.Bottles[0].count, "hotbar untouched by the failed pack");
            Assert.IsTrue(gm.TryBuyBusiness(PressSite, 0).success);
            Assert.IsTrue(gm.TryPack(Slice.ProductBourbon, PackageTiers.Brick).success);
            Assert.AreEqual(1, gm.Bottles.Count);
            Assert.AreEqual(PackageTiers.Brick, gm.Bottles[0].packageTier);
            Assert.AreEqual(1, gm.Bottles[0].count);
            Assert.AreEqual(20, BottleStocks.CountUnits(gm.State.player.bottles, Slice.ProductBourbon), "units conserved");
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.Packed));
        }

        [Test]
        public void Pack_RejectsUnknownTierLooseUnknownProduct()
        {
            GameManager gm = NewGame();
            gm.AddBottle(Slice.ProductBourbon, 1.0f);
            Assert.IsTrue(gm.TryPack(Slice.ProductBourbon, "crate").error.Contains("unknown package tier"));
            Assert.IsTrue(gm.TryPack(Slice.ProductBourbon, PackageTiers.Loose).error.Contains("cannot pack to loose"));
            Assert.IsTrue(gm.TryPack("nope", PackageTiers.Baggie).error.Contains("unknown product"));
            Assert.AreEqual(PackageTiers.Loose, gm.Bottles[0].packageTier);
            Assert.AreEqual(0, CountLog(gm, WorldEventTypes.Packed));
        }

        [Test]
        public void Pack_HotbarFull_RefusedAtomically()
        {
            GameManager gm = Owned();
            gm.State.FindBusiness(GrowSite, out CityState ash).labLevel = 1;
            // 7 distinct other stacks + one loose stack with 10 units -> packing 5 keeps the loose
            // stack alive and needs a new slot for the jar -> 9 > 8 slots -> refused.
            FillHotbarWithDistinctKeys(gm, 7);
            BottleStock loose = new BottleStock(Slice.ProductBourbon, 100, 10);
            gm.State.player.bottles.Add(loose);
            Assert.AreEqual(8, gm.Bottles.Count);
            CoreResult full = gm.TryPack(Slice.ProductBourbon, PackageTiers.Jar);
            Assert.IsFalse(full.success);
            Assert.IsTrue(full.error.Contains("slots full (8)"), full.error);
            Assert.AreEqual(10, loose.count, "loose stack unchanged");
            Assert.AreEqual(8, gm.Bottles.Count);
            // With exactly 5 loose the stack empties its slot and the jar takes it.
            loose.count = 5;
            Assert.IsTrue(gm.TryPack(Slice.ProductBourbon, PackageTiers.Jar).success);
            Assert.AreEqual(8, gm.Bottles.Count, "the freed slot holds the jar");
        }

        [Test]
        public void PackCrate_PacksLooseInCrate_WithoutHotbarSlotLimit()
        {
            GameManager gm = Owned();
            gm.State.FindBusiness(GrowSite, out CityState ash).labLevel = 1;
            BottleStocks.Add(ash.crate, Slice.ProductBourbon, 100, 12);
            Assert.IsTrue(gm.TryPackCrate(Slice.Ashford, Slice.ProductBourbon, PackageTiers.Jar).success);
            Assert.IsTrue(gm.TryPackCrate(Slice.Ashford, Slice.ProductBourbon, PackageTiers.Jar).success, "each call packs one jar (5 loose units)");
            int jars = 0, loose = 0;
            for (int i = 0; i < ash.crate.Count; i++)
            {
                if (ash.crate[i].packageTier == PackageTiers.Jar) jars += ash.crate[i].count;
                if (ash.crate[i].packageTier == PackageTiers.Loose) loose += ash.crate[i].count;
            }
            Assert.AreEqual(2, jars, "10 loose -> 2 jar packs");
            Assert.AreEqual(2, loose, "2 loose units stay");
            Assert.AreEqual(12, BottleStocks.CountUnits(ash.crate, Slice.ProductBourbon), "12 units conserved");
            Assert.AreEqual(2, CountLog(gm, WorldEventTypes.Packed));
            Assert.AreEqual(0, gm.Bottles.Count, "the hotbar was not touched");
        }

        [Test]
        public void Unpack_Container_BrickToJarThenJarToLoose_ConservesUnits()
        {
            GameManager gm = NewGame();
            string containerId;
            gm.TryCreateContainer(ContainerKinds.Trunk, Slice.Ashford, "", out containerId, 3);
            ContainerState c = gm.FindContainer(containerId);
            ContainerRules.Add(c, Stack("herb", PackageTiers.Brick, 1), 20);
            Assert.AreEqual(20, ContainerRules.CountUnits(c, "herb"));
            Assert.IsTrue(gm.TryUnpack(containerId, 0, PackageTiers.Jar).success);
            Assert.AreEqual(20, ContainerRules.CountUnits(c, "herb"), "brick -> 4 jars, units conserved");
            Assert.AreEqual(PackageTiers.Jar, c.stacks[0].packageTier);
            Assert.AreEqual(4, c.stacks[0].count);
            Assert.IsTrue(gm.TryUnpack(containerId, 0, PackageTiers.Loose).success);
            Assert.AreEqual(20, ContainerRules.CountUnits(c, "herb"), "one jar -> 5 loose, units conserved");
            Assert.AreEqual(2, CountLog(gm, WorldEventTypes.Unpacked), "both unpack steps logged");
            int jars = 0, loose = 0;
            for (int i = 0; i < c.stacks.Count; i++)
            {
                if (c.stacks[i].packageTier == PackageTiers.Jar) jars += c.stacks[i].count;
                if (c.stacks[i].packageTier == PackageTiers.Loose) loose += c.stacks[i].count;
            }
            Assert.AreEqual(3, jars);
            Assert.AreEqual(5, loose);
        }

        [Test]
        public void Unpack_BaggieToLoose_AndInvalidTargets()
        {
            GameManager gm = NewGame();
            string containerId;
            gm.TryCreateContainer(ContainerKinds.Rack, Slice.Ashford, "", out containerId, 2);
            ContainerState c = gm.FindContainer(containerId);
            ContainerRules.Add(c, Stack("herb", PackageTiers.Baggie, 2), 20);
            Assert.IsFalse(gm.TryUnpack(containerId, 0, PackageTiers.Jar).success, "cannot unpack upward");
            Assert.IsTrue(gm.TryUnpack(containerId, 0, PackageTiers.Loose).success, "baggie -> loose");
            Assert.AreEqual(2, ContainerRules.CountUnits(c, "herb"));
            Assert.AreEqual(2, c.stacks.Count, "loose stack + remaining baggie");
            Assert.IsTrue(gm.TryUnpack(containerId, 0, "weird").error.Contains("unknown package tier"));
            Assert.IsTrue(gm.TryUnpack(containerId, 9, PackageTiers.Loose).error.Contains("unknown container slot"));
            Assert.IsTrue(gm.TryUnpack("nope", 0, PackageTiers.Loose).error.Contains("unknown container"));
        }

        [Test]
        public void Unpack_ContainerFull_FailsAtomically()
        {
            GameManager gm = NewGame();
            string containerId;
            gm.TryCreateContainer(ContainerKinds.Safe, Slice.Ashford, "", out containerId, 1);
            ContainerState c = gm.FindContainer(containerId);
            ContainerRules.Add(c, Stack("herb", PackageTiers.Jar, 2), 20);
            CoreResult full = gm.TryUnpack(containerId, 0, PackageTiers.Loose);
            Assert.IsFalse(full.success);
            Assert.IsTrue(full.error.Contains("container full"), full.error);
            Assert.AreEqual(1, c.stacks.Count);
            Assert.AreEqual(PackageTiers.Jar, c.stacks[0].packageTier);
            Assert.AreEqual(2, c.stacks[0].count, "atomic: the jar pack was not opened");
        }

        [Test]
        public void Unpack_BrickToLoose_AndToBaggies()
        {
            ContainerState c = new ContainerState { id = "c1", kind = ContainerKinds.Pallet, maxSlots = 3 };
            ContainerRules.Add(c, Stack("herb", PackageTiers.Brick, 2), 20);
            PackageRules.UnpackInContainer(c, 0, PackageTiers.Baggie, 20);
            Assert.AreEqual(40, ContainerRules.CountUnits(c, "herb"), "1 brick -> 20 baggies; other brick untouched");
            int baggies = 0, bricks = 0;
            for (int i = 0; i < c.stacks.Count; i++)
            {
                if (c.stacks[i].packageTier == PackageTiers.Baggie) baggies += c.stacks[i].count;
                if (c.stacks[i].packageTier == PackageTiers.Brick) bricks += c.stacks[i].count;
            }
            Assert.AreEqual(20, baggies);
            Assert.AreEqual(1, bricks);
        }

        // ------------------------------------------------------------------ GameManager containers

        [Test]
        public void TryCreateContainer_ValidatesKindsDefaultsAndEvents()
        {
            GameManager gm = NewGame();
            string id;
            Assert.IsTrue(gm.TryCreateContainer(ContainerKinds.Rack, Slice.Ashford, "", out id).success);
            Assert.AreEqual("container_01", id);
            ContainerState rack = gm.FindContainer(id);
            Assert.AreEqual(12, rack.maxSlots);
            Assert.AreEqual(ContainerKinds.Rack, rack.kind);
            Assert.AreEqual(Slice.Ashford, rack.cityId);
            Assert.AreEqual(OwnerIds.Player, rack.ownerId);
            Assert.IsTrue(gm.TryCreateContainer(ContainerKinds.Safe, Slice.Ashford, "", out id).success);
            Assert.AreEqual(8, gm.FindContainer(id).maxSlots);
            Assert.IsTrue(gm.TryCreateContainer(ContainerKinds.Trunk, Slice.Ashford, "", out id).success);
            Assert.AreEqual(16, gm.FindContainer(id).maxSlots);
            Assert.IsTrue(gm.TryCreateContainer(ContainerKinds.Dealer, Slice.Ashford, "", out id).success);
            Assert.AreEqual(5, gm.FindContainer(id).maxSlots);
            Assert.IsTrue(gm.TryCreateContainer(ContainerKinds.Pallet, Slice.Ashford, "", out id).success);
            Assert.AreEqual(20, gm.FindContainer(id).maxSlots);
            Assert.IsTrue(gm.TryCreateContainer(ContainerKinds.Rack, Slice.Ashford, "", out id, ContainerRules.RackSlots(3, _cfg)).success);
            Assert.AreEqual(20, gm.FindContainer(id).maxSlots, "explicit maxSlots (large rack 20)");
            Assert.AreEqual(6, CountLog(gm, WorldEventTypes.ContainerCreated));

            Assert.IsTrue(gm.TryCreateContainer("nope", Slice.Ashford, "", out id).error.Contains("unknown container kind"));
            Assert.IsTrue(gm.TryCreateContainer(ContainerKinds.Hotbar, Slice.Ashford, "", out id).error.Contains("legacy view"));
            Assert.IsTrue(gm.TryCreateContainer(ContainerKinds.Crate, Slice.Ashford, "", out id).error.Contains("legacy view"));
            Assert.IsTrue(gm.TryCreateContainer(ContainerKinds.Rack, "nowhere", "", out id).error.Contains("unknown city"));
            Assert.IsTrue(gm.TryCreateContainer(ContainerKinds.Rack, Slice.Ashford, "no_site", out id).error.Contains("unknown site"));
            Assert.AreEqual(6, gm.Containers.Count);
        }

        [Test]
        public void TryMoveItem_ConservesUnits_AndValidates()
        {
            GameManager gm = NewGame();
            string aId, bId;
            gm.TryCreateContainer(ContainerKinds.Trunk, Slice.Ashford, "", out aId, 2);
            gm.TryCreateContainer(ContainerKinds.Pallet, Slice.Ashford, "", out bId, 1);
            ContainerState a = gm.FindContainer(aId);
            ContainerState b = gm.FindContainer(bId);
            ContainerRules.Add(a, Stack("herb", PackageTiers.Loose, 12), 20);
            Assert.IsTrue(gm.TryMoveItem(aId, 0, bId, 7).success);
            Assert.AreEqual(5, a.stacks[0].count);
            Assert.AreEqual(7, b.stacks[0].count);
            Assert.AreEqual(12, ContainerRules.CountUnits(a, "herb") + ContainerRules.CountUnits(b, "herb"), "units conserved");
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.ItemMoved));
            // b has one slot: at 18 only 2 free -> moving 3 overflows and is refused atomically.
            b.stacks[0].count = 18;
            CoreResult full = gm.TryMoveItem(aId, 0, bId, 3);
            Assert.IsFalse(full.success);
            Assert.IsTrue(full.error.Contains("target container full"), full.error);
            Assert.AreEqual(5, a.stacks[0].count);
            Assert.AreEqual(18, b.stacks[0].count);
            Assert.IsTrue(gm.TryMoveItem(aId, 0, bId, 2).success);
            Assert.AreEqual(3, a.stacks[0].count);
            Assert.AreEqual(20, b.stacks[0].count);
            Assert.IsFalse(gm.TryMoveItem(aId, 0, bId, 1).success, "b is full (1 slot x 20)");
            Assert.AreEqual(3, a.stacks[0].count);
            Assert.IsTrue(gm.TryMoveItem("nope", 0, bId, 1).error.Contains("unknown container"));
            Assert.IsTrue(gm.TryMoveItem(aId, 0, "nope", 1).error.Contains("unknown container"));
            Assert.IsTrue(gm.TryMoveItem(aId, 0, bId, 0).error.Contains("count must be >= 1"));
            Assert.IsTrue(gm.TryMoveItem(bId, 4, aId, 1).error.Contains("unknown container slot"));
        }

        [Test]
        public void DealerPouch_SaleReadsPouchAndBreaksPacks()
        {
            GameManager gm = Owned();
            gm.AddCleanCash(500);
            string pouchId;
            Assert.IsTrue(gm.TryCreateContainer(ContainerKinds.Dealer, Slice.Ashford, "", out pouchId).success);
            ContainerState pouch = gm.FindContainer(pouchId);
            Assert.IsTrue(ContainerRules.Add(pouch, Stack("herb", PackageTiers.Jar, 2), 20), "2 jar packs = 10 units");
            Assert.IsTrue(gm.TryHireStaff(StaffRoles.Dealer, Slice.Ashford, "").success);
            Assert.IsTrue(gm.TryAssignStaffContainer("staff_01", pouchId).success);
            Assert.IsTrue(gm.TryAssignStaffContainer("staff_01", "nope").error.Contains("unknown container"));
            string rackId;
            gm.TryCreateContainer(ContainerKinds.Rack, Slice.Ashford, "", out rackId);
            Assert.IsTrue(gm.TryAssignStaffContainer("staff_01", rackId).error.Contains("not a dealer pouch"));

            gm.AdvanceTicks(17); // tick 24 rollover: dealer sells staffDealerUnitsPerDay 4 units from the pouch
            StaffMember dealer = gm.Staff[0];
            CityState ash = gm.State.FindCity(Slice.Ashford);
            int unit = StaffRules.DealerUnitPrice(gm, ash, _catalog.FindProduct("herb"));
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.DealerSold));
            Assert.AreEqual("Dealer sold 4 Heartland Green — $" + (4 * unit) + " dirty.", gm.State.log[gm.State.log.Count - 1].summary);
            Assert.AreEqual(4 * unit, gm.State.player.dirtyCash, "4 units x unit price (with the preferred-product tip)");
            Assert.AreEqual(6, ContainerRules.CountUnits(pouch, "herb"), "pouch: 10 - 4 = 6 units (1 jar + 1 loose leftover)");
            int jarPacks = 0, loose = 0;
            for (int i = 0; i < pouch.stacks.Count; i++)
            {
                if (pouch.stacks[i].packageTier == PackageTiers.Jar) jarPacks += pouch.stacks[i].count;
                if (pouch.stacks[i].packageTier == PackageTiers.Loose) loose += pouch.stacks[i].count;
            }
            Assert.AreEqual(1, jarPacks);
            Assert.AreEqual(1, loose, "partial jar broken into 1 loose unit");
            Assert.AreEqual(24, dealer.lastActionTick);
        }

        [Test]
        public void DealerPouch_FallsBackToCityCrateWhenPouchEmpty()
        {
            GameManager gm = Owned();
            gm.AddCleanCash(500);
            string pouchId;
            gm.TryCreateContainer(ContainerKinds.Dealer, Slice.Ashford, "", out pouchId);
            gm.TryHireStaff(StaffRoles.Dealer, Slice.Ashford, "");
            gm.TryAssignStaffContainer("staff_01", pouchId);
            BottleStocks.Add(gm.State.FindCity(Slice.Ashford).crate, "herb", 100, 4);
            gm.AdvanceTicks(17); // tick 24
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.DealerSold), "sells from the crate when the pouch has no stock");
            Assert.AreEqual(0, ContainerRules.CountUnits(gm.FindContainer(pouchId), null));
            Assert.AreEqual(0, StashRules.UnitsOf(gm.State.FindCity(Slice.Ashford).crate, "herb"));
        }

        // ------------------------------------------------------------------ save / migration / normalise

        [Test]
        public void SaveRoundTrip_PreservesContainersTiersAndPouch()
        {
            MemorySaveStore store = new MemorySaveStore();
            FakeStateSerializer serializer = new FakeStateSerializer();
            SaveSystem saves = new SaveSystem(serializer, store);
            GameManager gm = new GameManager(_cfg, _catalog, saves);
            gm.NewGame();
            gm.TryBuyBusiness(PressSite, 0);
            gm.AddCleanCash(500);
            for (int i = 0; i < 20; i++) gm.AddBottle(Slice.ProductBourbon, 1.0f);
            Assert.IsTrue(gm.TryPack(Slice.ProductBourbon, PackageTiers.Brick).success);
            string pouchId, rackId;
            gm.TryCreateContainer(ContainerKinds.Dealer, Slice.Ashford, "", out pouchId);
            gm.TryCreateContainer(ContainerKinds.Rack, Slice.Ashford, "", out rackId);
            ContainerRules.Add(gm.FindContainer(pouchId), Stack("herb", PackageTiers.Jar, 2), 20);
            ContainerRules.Add(gm.FindContainer(rackId), Stack("chips", PackageTiers.Loose, 7, 1.05f, "big_head", new[] { "hot_sauce" }), 20);
            string stashId;
            gm.TryCreateStash(Slice.Ashford, StashKinds.Room, out stashId);
            BottleStocks.Add(gm.State.FindCity(Slice.Ashford).crate, "herb", 100, 3);
            gm.TryDepositStash(stashId, "herb", 3);
            gm.TryHireStaff(StaffRoles.Dealer, Slice.Ashford, "");
            gm.TryAssignStaffContainer("staff_01", pouchId);

            Assert.IsTrue(saves.Save(gm.State), "save");
            SaveLoadResult result = saves.Load();
            Assert.IsTrue(result.success, result.error);
            Assert.IsFalse(result.migrated);
            Assert.AreEqual(13, result.fromSchemaVersion);
            Assert.AreEqual(StateSnapshot.Dump(gm.State), StateSnapshot.Dump(result.state), "v9 state round-trips deep-equal");
            Assert.AreEqual(PackageTiers.Brick, result.state.player.bottles[0].packageTier);
            Assert.AreEqual(3, result.state.player.containers.Count, "dealer pouch + rack + the stash mirror");
            Assert.AreEqual(pouchId, result.state.player.staff[0].containerId);
        }

        [Test]
        public void MigrationV8ToV9_DefaultsContainersAndLooseTier()
        {
            WorldState v8 = GameManager.CreateNewState(_cfg, _catalog);
            v8.schemaVersion = 8;
            v8.player.containers = null;
            v8.player.bottles.Add(new BottleStock(Slice.ProductBourbon, 100, 2));
            v8.player.stashes.Add(new StashState { id = "stash_1", kind = StashKinds.Room, cityId = Slice.Ashford, capacity = 12 });
            v8.player.staff.Add(new StaffMember { id = "staff_01", role = StaffRoles.Dealer, cityId = Slice.Ashford });

            WorldState migrated = SaveMigration.Migrate(v8);

            Assert.AreEqual(SaveMigration.CurrentVersion, migrated.schemaVersion);
            Assert.IsNotNull(migrated.player.containers);
            Assert.AreEqual(0, migrated.player.containers.Count);
            Assert.AreEqual(PackageTiers.Loose, migrated.player.bottles[0].packageTier);
            Assert.AreEqual("", migrated.player.stashes[0].containerId);
            Assert.AreEqual("", migrated.player.staff[0].containerId);
        }

        [Test]
        public void Normalise_RepairsContainersStacksAndBottleTiers()
        {
            WorldState state = GameManager.CreateNewState(_cfg, _catalog);
            state.player.containers.Add(null);
            state.player.containers.Add(new ContainerState { id = "", kind = "rack" });
            ContainerState c = new ContainerState { id = "container_01", kind = "rack", cityId = null, siteId = null, ownerId = null, maxSlots = -3 };
            c.stacks.Add(null);
            c.stacks.Add(new ItemStack { itemId = "", productId = "herb", ingredientIds = new List<string> { "hot_sauce", "", "pickle_juice" }, effectId = null, quality = float.NaN, packageTier = "weird", count = 4 });
            c.stacks.Add(new ItemStack { itemId = "herb", productId = "herb", quality = 1f, packageTier = PackageTiers.Loose, count = 0 });
            state.player.containers.Add(c);
            state.player.bottles.Add(new BottleStock(Slice.ProductBourbon, 100, 2) { packageTier = "mystery" });
            state.player.bottles.Add(new BottleStock(Slice.ProductBourbon, 100, 3));

            SaveMigration.Normalise(state);

            Assert.AreEqual(1, state.player.containers.Count, "null and blank-id containers dropped");
            ContainerState fixedC = state.player.containers[0];
            Assert.AreEqual(0, fixedC.maxSlots, "negative maxSlots repaired");
            Assert.AreEqual("", fixedC.cityId);
            Assert.AreEqual(1, fixedC.stacks.Count, "null and zero-count stacks dropped");
            ItemStack s = fixedC.stacks[0];
            Assert.AreEqual("herb", s.itemId, "empty itemId falls back to productId");
            Assert.AreEqual(2, s.ingredientIds.Count, "ingredients canonicalised");
            Assert.AreEqual("hot_sauce", s.ingredientIds[0]);
            Assert.AreEqual(1f, s.quality, 1e-5f, "NaN quality repaired");
            Assert.AreEqual(PackageTiers.Loose, s.packageTier, "unknown tier repaired to loose");
            Assert.AreEqual("", s.effectId);
            // Both bottles repair to the loose tier and keep the same key -> Normalise merges them.
            Assert.AreEqual(1, state.player.bottles.Count, "repaired bottle tier stacks merged");
            Assert.AreEqual(PackageTiers.Loose, state.player.bottles[0].packageTier, "unknown bottle tier repaired");
            Assert.AreEqual(5, state.player.bottles[0].count);
        }
    }
}
