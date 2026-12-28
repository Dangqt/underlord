using System;
using System.Collections.Generic;
using Underlord.Core;
using Underlord.UI;

namespace Underlord.HandsVerifier
{
    /// <summary>
    /// HUD ingredient pouch view-model (HotbarFormat.Pouch / PouchView / PouchChip, UL.Gameplay /
    /// namespace Underlord.UI, pure BCL) over the REAL Core ingredient inventory (GameManager.Ingredients
    /// / IngredientStock / AddIngredient / TryConsumeIngredient / ClearIngredients / OnIngredientsChanged).
    /// HotbarHudUI itself (HUD_Pouch nodes, sprite fallback, event wiring) is validated by the real-DLL
    /// csc compile only.
    /// </summary>
    public static partial class Tests
    {
        public static void RegisterHotbarPouch(List<KeyValuePair<string, Action>> l)
        {
            l.Add(T("HotbarPouch_Pure_Chips_Order_Overflow_CountText", HotbarPouch_Pure_Chips_Order_Overflow_CountText));
            l.Add(T("HotbarPouch_RealCore_Add_Purchase_Consume_StateReplace", HotbarPouch_RealCore_Add_Purchase_Consume_StateReplace));
        }

        // ------------------------------------------------------------------ 1. pure view-model

        private static void HotbarPouch_Pure_Chips_Order_Overflow_CountText()
        {
            // constants
            Check.Equal(6, HotbarFormat.PouchMaxChips, "PouchMaxChips = 6");
            Check.Equal("MIX-INS", HotbarFormat.PouchCaption, "PouchCaption = MIX-INS");
            Check.Near(34f, HotbarFormat.PouchHeight, 1e-6f, "PouchHeight = 34");
            Check.Near(6f, HotbarFormat.PouchGap, 1e-6f, "PouchGap = 6");

            // count / overflow copy
            Check.Equal("\u00D73", HotbarFormat.PouchCountText(3), "PouchCountText(3) = ×3");
            Check.Equal("\u00D720", HotbarFormat.PouchCountText(20), "PouchCountText(20) = ×20");
            Check.Equal("", HotbarFormat.PouchCountText(0), "PouchCountText(0) = ''");
            Check.Equal("", HotbarFormat.PouchCountText(-4), "PouchCountText(negative) = ''");
            Check.Equal("+3", HotbarFormat.PouchMoreText(3), "PouchMoreText(3) = +3");
            Check.Equal("+12", HotbarFormat.PouchMoreText(12), "PouchMoreText(12) = +12");
            Check.Equal("", HotbarFormat.PouchMoreText(0), "PouchMoreText(0) = ''");
            Check.Equal("", HotbarFormat.PouchMoreText(-2), "PouchMoreText(negative) = ''");

            // null / empty -> empty view, not visible
            PouchView none = HotbarFormat.Pouch((IReadOnlyList<IngredientStock>)null, null);
            Check.Equal(0, none.Chips.Count, "null stocks -> 0 chips");
            Check.Equal(0, none.Overflow, "null stocks -> overflow 0");
            Check.Equal(0, none.TotalCount, "null stocks -> total 0");
            Check.False(none.Visible, "null stocks -> not visible");
            PouchView emptyList = HotbarFormat.Pouch(new List<IngredientStock>(), null);
            Check.Equal(0, emptyList.Chips.Count, "empty list -> 0 chips");
            Check.False(emptyList.Visible, "empty list -> not visible");

            // skip null / zero / negative / blank ids, keep stack order, names resolved + fallback
            List<IngredientStock> stocks = new List<IngredientStock>
            {
                new IngredientStock("chili", 3),
                null,
                new IngredientStock("mint", 0),        // zero -> skipped
                new IngredientStock("   ", 5),         // blank id -> skipped
                new IngredientStock("", 2),            // empty id -> skipped
                new IngredientStock("syrup", -1),      // negative -> skipped
                new IngredientStock("lime", 1),
                new IngredientStock("dried_herb", 2),  // no name resolver -> Title(id)
            };
            Func<string, string> nameOf = delegate(string id)
            {
                if (id == "chili") return "Chili";
                if (id == "lime") return "  Lime Zest  ";   // trimmed
                if (id == "dried_herb") return "   ";       // whitespace -> fallback Title(id)
                return null;
            };
            PouchView view = HotbarFormat.Pouch(stocks, nameOf);
            Check.True(view.Visible, "valid stacks -> visible");
            Check.Equal(3, view.Chips.Count, "3 valid stacks -> 3 chips");
            Check.Equal(0, view.Overflow, "no overflow under maxChips");
            Check.Equal(6, view.TotalCount, "TotalCount sums the valid stacks (3 + 1 + 2)");

            PouchChip c0 = view.Chips[0];
            Check.Equal("chili", c0.IngredientId, "chip 0 id (order kept)");
            Check.Equal("chili", c0.IconId, "chip 0 IconId = ingredientId");
            Check.Equal("Chili", c0.Name, "chip 0 name from resolver");
            Check.Equal(3, c0.Count, "chip 0 count");
            Check.Equal("\u00D73", c0.CountText, "chip 0 CountText ×3");
            PouchChip c1 = view.Chips[1];
            Check.Equal("lime", c1.IngredientId, "chip 1 id (skipped entries dropped)");
            Check.Equal("Lime Zest", c1.Name, "chip 1 name trimmed");
            Check.Equal("\u00D71", c1.CountText, "chip 1 CountText ×1");
            PouchChip c2 = view.Chips[2];
            Check.Equal("dried_herb", c2.IngredientId, "chip 2 id");
            Check.Equal("dried_herb", c2.IconId, "chip 2 IconId = ingredientId");
            Check.Equal("Dried herb", c2.Name, "whitespace resolver -> Title('dried_herb')");
            Check.Equal("\u00D72", c2.CountText, "chip 2 CountText ×2");

            // null resolver -> Title(id) fallback
            PouchView titled = HotbarFormat.Pouch(new List<IngredientStock> { new IngredientStock("dried_herb", 2) }, null);
            Check.Equal("Dried herb", titled.Chips[0].Name, "null resolver -> Title('dried_herb')");
            PouchView nullName = HotbarFormat.Pouch(new List<IngredientStock> { new IngredientStock("dried_herb", 2) }, delegate(string id) { return null; });
            Check.Equal("Dried herb", nullName.Chips[0].Name, "resolver returning null -> Title");

            // maxChips / overflow: 8 distinct stacks (counts 1..8 -> total 36)
            List<IngredientStock> eight = new List<IngredientStock>();
            for (int i = 0; i < 8; i++) eight.Add(new IngredientStock("ing_" + (i + 1), i + 1));
            int[] countsBefore = new int[8];
            for (int i = 0; i < 8; i++) countsBefore[i] = eight[i].count;

            PouchView six = HotbarFormat.Pouch(eight, null, HotbarFormat.PouchMaxChips);
            Check.Equal(6, six.Chips.Count, "8 stacks / max 6 -> 6 chips");
            Check.Equal(2, six.Overflow, "8 stacks / max 6 -> overflow 2");
            Check.Equal(36, six.TotalCount, "TotalCount covers chips + overflow (1+..+8)");
            Check.True(six.Visible, "6 chips -> visible");
            Check.Equal("+2", HotbarFormat.PouchMoreText(six.Overflow), "overflow read-out +2");
            for (int i = 0; i < 6; i++)
            {
                Check.Equal("ing_" + (i + 1), six.Chips[i].IngredientId, "chip " + i + " id keeps stack order");
                Check.Equal(i + 1, six.Chips[i].Count, "chip " + i + " count");
                Check.Equal("\u00D7" + (i + 1), six.Chips[i].CountText, "chip " + i + " CountText");
            }
            Check.Equal(8, eight.Count, "source list not mutated (count)");
            for (int i = 0; i < 8; i++) Check.Equal(countsBefore[i], eight[i].count, "source stack count unchanged at " + i);

            PouchView three = HotbarFormat.Pouch(eight, null, 3);
            Check.Equal(3, three.Chips.Count, "maxChips 3 -> 3 chips");
            Check.Equal(5, three.Overflow, "maxChips 3 -> overflow 5");
            Check.Equal(36, three.TotalCount, "maxChips 3 -> TotalCount still 36");

            PouchView zeroMax = HotbarFormat.Pouch(eight, null, 0);
            Check.Equal(0, zeroMax.Chips.Count, "maxChips 0 -> no chips");
            Check.Equal(8, zeroMax.Overflow, "maxChips 0 -> all overflow");
            Check.Equal(36, zeroMax.TotalCount, "maxChips 0 -> TotalCount 36");
            Check.False(zeroMax.Visible, "maxChips 0 -> no chips -> not visible");

            PouchView negMax = HotbarFormat.Pouch(eight, null, -5);
            Check.Equal(0, negMax.Chips.Count, "negative maxChips -> no chips");
            Check.Equal(8, negMax.Overflow, "negative maxChips -> all overflow");

            PouchView all = HotbarFormat.Pouch(eight, null, 100);
            Check.Equal(8, all.Chips.Count, "maxChips 100 -> all 8 chips");
            Check.Equal(0, all.Overflow, "maxChips 100 -> no overflow");
            Check.Equal("", HotbarFormat.PouchMoreText(all.Overflow), "no overflow -> no '+N'");
        }

        // ------------------------------------------------------------------ 2. real Core inventory

        private static void HotbarPouch_RealCore_Add_Purchase_Consume_StateReplace()
        {
            // no game / no state -> empty view, not visible
            SetInstance(null);
            PouchView noGame = HotbarFormat.Pouch((GameManager)null);
            Check.Equal(0, noGame.Chips.Count, "null GameManager -> 0 chips");
            Check.False(noGame.Visible, "null GameManager -> not visible");
            GameManager empty = new GameManager(NewConfig(), NewCatalog());
            PouchView noState = HotbarFormat.Pouch(empty);
            Check.Equal(0, noState.Chips.Count, "GameManager without State -> 0 chips");
            Check.False(noState.Visible, "GameManager without State -> not visible");

            // fresh real game: nothing carried -> pouch hidden
            GameManager gm = NewGame();
            SetInstance(gm);
            PouchView fresh = HotbarFormat.Pouch(gm);
            Check.Equal(0, fresh.Chips.Count, "fresh game -> 0 chips");
            Check.Equal(0, fresh.TotalCount, "fresh game -> TotalCount 0");
            Check.False(fresh.Visible, "fresh game -> pouch not visible");

            // capture the Core event the HUD listens to (OnIngredientsChanged)
            List<string> events = new List<string>();
            Action<string, int> handler = delegate(string id, int newCount) { events.Add(id + ":" + newCount); };
            GameEvents.OnIngredientsChanged += handler;
            try
            {
                // buy 2 chili: event fires, pouch shows the chip immediately
                Check.True(gm.AddIngredient("chili", 2).success, "fixture: AddIngredient chili x2");
                Check.Equal("chili:2", events.Count > 0 ? events[events.Count - 1] : "", "OnIngredientsChanged('chili', 2) raised");
                PouchView one = HotbarFormat.Pouch(gm);
                Check.True(one.Visible, "one ingredient -> pouch visible");
                Check.Equal(1, one.Chips.Count, "one chip");
                Check.Equal("chili", one.Chips[0].IngredientId, "chip id = chili");
                Check.Equal("chili", one.Chips[0].IconId, "chip icon id = chili");
                Check.Equal("Chili", one.Chips[0].Name, "chip name = catalog displayName 'Chili'");
                Check.Equal(2, one.Chips[0].Count, "chip count 2");
                Check.Equal("\u00D72", one.Chips[0].CountText, "chip CountText ×2");
                Check.Equal(2, one.TotalCount, "TotalCount 2");

                // buy 3 more chili: same stack increments right after the purchase
                Check.True(gm.AddIngredient("chili", 3).success, "fixture: AddIngredient chili x3");
                Check.Equal("chili:5", events[events.Count - 1], "OnIngredientsChanged('chili', 5) raised");
                PouchView topped = HotbarFormat.Pouch(gm);
                Check.Equal(1, topped.Chips.Count, "still one chip after topping up");
                Check.Equal(5, topped.Chips[0].Count, "chip count 5 right after the purchase");
                Check.Equal("\u00D75", topped.Chips[0].CountText, "chip CountText ×5");
                Check.Equal(5, topped.TotalCount, "TotalCount 5");

                // second ingredient -> appended after chili (acquisition order)
                Check.True(gm.AddIngredient("mint", 1).success, "fixture: AddIngredient mint x1");
                Check.Equal("mint:1", events[events.Count - 1], "OnIngredientsChanged('mint', 1) raised");
                PouchView two = HotbarFormat.Pouch(gm);
                Check.Equal(2, two.Chips.Count, "two chips");
                Check.Equal("chili", two.Chips[0].IngredientId, "stack order: chili first");
                Check.Equal("mint", two.Chips[1].IngredientId, "stack order: mint second");
                Check.Equal("Mint", two.Chips[1].Name, "mint name = catalog displayName");
                Check.Equal("\u00D71", two.Chips[1].CountText, "mint ×1");
                Check.Equal(6, two.TotalCount, "TotalCount 6");

                // consume 2 chili (mix-in used): count drops, chip stays first
                Check.True(gm.TryConsumeIngredient("chili", 2), "fixture: TryConsumeIngredient chili x2");
                Check.Equal("chili:3", events[events.Count - 1], "OnIngredientsChanged('chili', 3) raised");
                PouchView used = HotbarFormat.Pouch(gm);
                Check.Equal(2, used.Chips.Count, "still two chips");
                Check.Equal(3, used.Chips[0].Count, "chili count 3");
                Check.Equal("\u00D73", used.Chips[0].CountText, "chili ×3");
                Check.Equal(4, used.TotalCount, "TotalCount 4");

                // consume the rest of the chili: stack removed, mint remains
                Check.True(gm.TryConsumeIngredient("chili", 3), "fixture: TryConsumeIngredient chili x3");
                Check.Equal("chili:0", events[events.Count - 1], "OnIngredientsChanged('chili', 0) raised");
                PouchView mintOnly = HotbarFormat.Pouch(gm);
                Check.Equal(1, mintOnly.Chips.Count, "chili emptied -> one chip");
                Check.Equal("mint", mintOnly.Chips[0].IngredientId, "remaining chip = mint");
                Check.Equal(1, mintOnly.TotalCount, "TotalCount 1");

                // ClearIngredients -> bulk event, pouch hidden again
                gm.ClearIngredients();
                Check.Equal(":0", events[events.Count - 1], "OnIngredientsChanged('', 0) bulk raised");
                PouchView cleared = HotbarFormat.Pouch(gm);
                Check.Equal(0, cleared.Chips.Count, "cleared -> 0 chips");
                Check.False(cleared.Visible, "cleared -> pouch not visible");
            }
            finally
            {
                GameEvents.OnIngredientsChanged -= handler;
            }

            // state replace: ingredients added to the old state do not leak into the new one
            Check.True(gm.AddIngredient("chili", 4).success, "fixture: chili x4 before NewGame");
            Check.Equal(1, HotbarFormat.Pouch(gm).Chips.Count, "old state: one chip");
            gm.NewGame();
            PouchView replaced = HotbarFormat.Pouch(gm);
            Check.Equal(0, replaced.Chips.Count, "after NewGame: 0 chips");
            Check.False(replaced.Visible, "after NewGame: pouch not visible");

            // 8 distinct ingredients (custom catalog) -> 6 chips + overflow 2 + "+2", TotalCount 16
            WorldCatalog cat = NewCatalog();
            for (int i = 0; i < 8; i++)
            {
                cat.ingredients.Add(new IngredientData { id = "mix_" + i, displayName = "Mix " + (i + 1), cost = 5, valueAdd = 2, potency = 1, effectId = "big_head" });
            }
            GameManager big = new GameManager(NewConfig(), cat);
            big.NewGame();
            for (int i = 0; i < 8; i++) Check.True(big.AddIngredient("mix_" + i, 2).success, "fixture: mix_" + i + " x2");
            PouchView many = HotbarFormat.Pouch(big);
            Check.True(many.Visible, "8 ingredients -> visible");
            Check.Equal(6, many.Chips.Count, "8 ingredients -> 6 chips");
            Check.Equal(2, many.Overflow, "8 ingredients -> overflow 2");
            Check.Equal(16, many.TotalCount, "TotalCount 16 (8 x 2)");
            Check.Equal("+2", HotbarFormat.PouchMoreText(many.Overflow), "overflow read-out +2");
            Check.Equal("mix_0", many.Chips[0].IngredientId, "first chip mix_0");
            Check.Equal("Mix 1", many.Chips[0].Name, "first chip name Mix 1");
            Check.Equal("mix_5", many.Chips[5].IngredientId, "sixth chip mix_5");
            Check.Equal("Mix 6", many.Chips[5].Name, "sixth chip name Mix 6");
            PouchView few = HotbarFormat.Pouch(big, 3);
            Check.Equal(3, few.Chips.Count, "maxChips 3 -> 3 chips");
            Check.Equal(5, few.Overflow, "maxChips 3 -> overflow 5");
            Check.Equal(16, few.TotalCount, "maxChips 3 -> TotalCount 16");
            Check.Equal("+5", HotbarFormat.PouchMoreText(few.Overflow), "overflow read-out +5");

            SetInstance(null);
        }
    }
}
