using System;
using System.Collections.Generic;
using Underlord.Core;
using Underlord.UI;

namespace Underlord.HandsVerifier
{
    /// <summary>
    /// Phase 1 HUD hotbar view-model (HotbarFormat, UL.Gameplay / namespace Underlord.UI, pure BCL):
    /// copy + tokens + the 8-slot mapper over the REAL carried record (PlayerProgress.bottles /
    /// BottleStock / BottleStocks) with the REAL Core GameManager (NewGame -> AddProductUnits /
    /// AddBottle(BottleStock) -> TryTakeBottle / ClearBottles), the config slot/stack limits, the
    /// selection rule and the keycap badge geometry. No Unity UI types (HotbarHudUI itself is validated
    /// by the real-DLL csc compile only).
    /// </summary>
    public static partial class Tests
    {
        public static void RegisterHotbar(List<KeyValuePair<string, Action>> l)
        {
            l.Add(T("HotbarFormat_PureCopy_And_Tokens_Table", HotbarFormat_PureCopy_And_Tokens_Table));
            l.Add(T("HotbarFormat_Slots_Padding_Truncation_Limits_NoMutation", HotbarFormat_Slots_Padding_Truncation_Limits_NoMutation));
            l.Add(T("HotbarFormat_RealCore_Add_Add_Take_Clear_Slots", HotbarFormat_RealCore_Add_Add_Take_Clear_Slots));
            l.Add(T("HotbarFormat_RealCore_StateReplace_Collapse_Config", HotbarFormat_RealCore_StateReplace_Collapse_Config));
            l.Add(T("HotbarFormat_NextSelected_And_KeycapBadgeGeometry", HotbarFormat_NextSelected_And_KeycapBadgeGeometry));
            // --- HUD ingredient pouch view-model (HotbarFormat.Pouch, TestsHotbarPouch.cs)
            RegisterHotbarPouch(l);
        }

        // ------------------------------------------------------------------ 1. pure copy + tokens

        private static void HotbarFormat_PureCopy_And_Tokens_Table()
        {
            // tokens -> hex (mirror UiKit palette)
            Check.Equal("#F5F1E6", HotbarFormat.ColorOf(HotbarFormat.ColorCream), "cream");
            Check.Equal("#FFD27A", HotbarFormat.ColorOf(HotbarFormat.ColorAmber), "amber");
            Check.Equal("#BEC8D8", HotbarFormat.ColorOf(HotbarFormat.ColorMuted), "muted");
            Check.Equal("#FF9A8C", HotbarFormat.ColorOf(HotbarFormat.ColorRed), "red");
            Check.Equal("#9AD6A0", HotbarFormat.ColorOf(HotbarFormat.ColorGreen), "green");
            Check.Equal("#0F0D0C", HotbarFormat.ColorOf(HotbarFormat.ColorInk), "ink");
            Check.Equal("#3A322C", HotbarFormat.ColorOf(HotbarFormat.ColorLine), "line");
            Check.Equal("#1C1815", HotbarFormat.ColorOf(HotbarFormat.ColorPanel), "panel");
            Check.Equal("#14110F", HotbarFormat.ColorOf(HotbarFormat.ColorDeep), "deep");
            Check.Equal("#0F0D0C", HotbarFormat.ColorOf(HotbarFormat.ColorBg), "bg");
            Check.Equal("", HotbarFormat.ColorOf("nope"), "unknown token -> ''");
            Check.Equal("", HotbarFormat.ColorOf(null), "null token -> ''");
            Check.Equal("amber", HotbarFormat.SelectedSlotColor, "selected slot outline token amber #FFD27A");
            Check.Equal("amber", HotbarFormat.KeycapBadgeColor, "keycap badge pill token amber");
            Check.Equal("ink", HotbarFormat.KeycapBadgeTextColor, "keycap badge key text token ink #0F0D0C");
            Check.Equal("#FFD27A", HotbarFormat.ColorOf(HotbarFormat.SelectedSlotColor), "selected slot = #FFD27A");
            Check.Equal("#0F0D0C", HotbarFormat.ColorOf(HotbarFormat.KeycapBadgeTextColor), "badge text = #0F0D0C");
            Check.Near(0.35f, HotbarFormat.EmptyAlpha, 1e-6f, "empty alpha 0.35");
            Check.Equal(10, HotbarFormat.LabelMaxChars, "label max 10 chars");
            Check.Equal(8, HotbarFormat.DefaultSlots, "8 slots");
            Check.Equal(8, HotbarFormat.MaxSlots, "8 max");

            // Title (product-id fallback)
            Check.Equal("Bourbon", HotbarFormat.Title("bourbon"), "Title('bourbon')");
            Check.Equal("Legend green", HotbarFormat.Title("legend_green"), "Title('legend_green')");
            Check.Equal("Packs x2", HotbarFormat.Title("packs-x2"), "Title('packs-x2')");
            Check.Equal("", HotbarFormat.Title(""), "Title('')");
            Check.Equal("", HotbarFormat.Title(null), "Title(null)");

            // ShortLabel (<= 10 chars, flattened)
            Check.Equal("Herb", HotbarFormat.ShortLabel("Herb"), "short label unchanged");
            Check.Equal("House Chip", HotbarFormat.ShortLabel("House Chip"), "10 chars fits unchanged");
            Check.Equal("House Chi\u2026", HotbarFormat.ShortLabel("House Chips"), "11 chars cut to 9 + ellipsis (10)");
            Check.Equal("House Chi\u2026", HotbarFormat.ShortLabel("House Chips Deluxe"), "long name cut to 9 + ellipsis (10)");
            Check.Equal("Small-bat\u2026", HotbarFormat.ShortLabel("Small-batch bourbon"), "long name cut to 10");
            Check.Equal("A B", HotbarFormat.ShortLabel("  A   \t B \n"), "whitespace collapsed + trimmed");
            Check.Equal("\u2026", HotbarFormat.ShortLabel("Longer", 1), "maxChars 1 -> ellipsis");
            Check.Equal("", HotbarFormat.ShortLabel(null), "null label -> ''");
            Check.Equal("", HotbarFormat.ShortLabel("x", 0), "maxChars 0 -> ''");
            Check.True(HotbarFormat.ShortLabel("Small-batch bourbon").Length <= HotbarFormat.LabelMaxChars, "never longer than 10");

            // tiers
            Check.Equal("L", HotbarFormat.TierShort(PackageTiers.Loose), "loose glyph L");
            Check.Equal("B", HotbarFormat.TierShort(PackageTiers.Baggie), "baggie glyph B");
            Check.Equal("J", HotbarFormat.TierShort(PackageTiers.Jar), "jar glyph J");
            Check.Equal("Br", HotbarFormat.TierShort(PackageTiers.Brick), "brick glyph Br");
            Check.Equal("L", HotbarFormat.TierShort("nonsense"), "unknown tier -> loose");
            Check.Equal("L", HotbarFormat.TierShort(null), "null tier -> loose");
            Check.Equal("cream", HotbarFormat.TierColorKey(PackageTiers.Loose), "loose colour cream");
            Check.Equal("green", HotbarFormat.TierColorKey(PackageTiers.Baggie), "baggie colour green");
            Check.Equal("amber", HotbarFormat.TierColorKey(PackageTiers.Jar), "jar colour amber");
            Check.Equal("red", HotbarFormat.TierColorKey(PackageTiers.Brick), "brick colour red");
            Check.Equal("cream", HotbarFormat.TierColorKey(""), "unknown tier colour -> cream");

            // count text
            Check.Equal("\u00D75", HotbarFormat.CountText(5), "CountText(5) = ×5");
            Check.Equal("\u00D75", HotbarFormat.CountText(5, 20), "CountText(5, 20) = ×5");
            Check.Equal("20/20", HotbarFormat.CountText(20, 20), "full stack = 20/20");
            Check.Equal("25/20", HotbarFormat.CountText(25, 20), "over-limit stack = 25/20");
            Check.Equal("\u00D720", HotbarFormat.CountText(20, 0), "no limit -> ×20");
            Check.Equal("", HotbarFormat.CountText(0, 20), "CountText(0) = ''");
            Check.Equal("", HotbarFormat.CountText(-3, 20), "CountText(negative) = ''");

            // quality fill / tint
            Check.Near(100f / 120f, HotbarFormat.Fill01(100), 1e-5f, "Fill01(100) = 100/120");
            Check.Near(80f / 120f, HotbarFormat.Fill01(80), 1e-5f, "Fill01(80) = 80/120");
            Check.Near(1f, HotbarFormat.Fill01(120), 1e-6f, "Fill01(120) = 1");
            Check.Near(1f, HotbarFormat.Fill01(150), 1e-6f, "Fill01(150) clamps to 1");
            Check.Near(0f, HotbarFormat.Fill01(0), 1e-6f, "Fill01(0) = 0");
            Check.Near(100f / 120f, HotbarFormat.Fill01(100, 0f), 1e-5f, "max <= 0 falls back to 120");
            Check.Near(100f / 120f, HotbarFormat.Fill01(100, float.NaN), 1e-5f, "NaN max falls back to 120");
            Check.Equal("green", HotbarFormat.QualityColorKey(120), "quality 120 -> green");
            Check.Equal("green", HotbarFormat.QualityColorKey(100), "quality 100 -> green");
            Check.Equal("amber", HotbarFormat.QualityColorKey(80), "quality 80 -> amber");
            Check.Equal("amber", HotbarFormat.QualityColorKey(0), "quality 0 -> amber");

            // capacity / slots / keycaps
            Check.Equal("5 / 8 slots", HotbarFormat.CapacityLine(5, 8), "CapacityLine(5, 8)");
            Check.Equal("0 / 0 slots", HotbarFormat.CapacityLine(-2, -1), "CapacityLine clamps negatives to 0");
            Check.Equal(8, HotbarFormat.SlotCount(8), "SlotCount(8)");
            Check.Equal(3, HotbarFormat.SlotCount(3), "SlotCount(3)");
            Check.Equal(1, HotbarFormat.SlotCount(1), "SlotCount(1)");
            Check.Equal(8, HotbarFormat.SlotCount(0), "SlotCount(0) legacy -> 8");
            Check.Equal(8, HotbarFormat.SlotCount(-4), "SlotCount(-4) legacy -> 8");
            Check.Equal(8, HotbarFormat.SlotCount(20), "SlotCount(20) clamps to 8");
            Check.Equal("1", HotbarFormat.Keycap(0), "Keycap(0) = 1");
            Check.Equal("8", HotbarFormat.Keycap(7), "Keycap(7) = 8");
            Check.Equal("1", HotbarFormat.Keycap(-5), "Keycap(-5) clamps to 1");
            Check.Equal("8", HotbarFormat.Keycap(99), "Keycap(99) clamps to 8");
            Check.Equal("product_bourbon", HotbarFormat.IconId("bourbon"), "IconId");
            Check.Equal("", HotbarFormat.IconId(""), "IconId('')");

            // prompt + keycap (parity with HudFormat.Prompt)
            Check.Equal("[E] Talk to Darla", HotbarFormat.PromptWithKeycap("Talk to Darla", "E"), "PromptWithKeycap");
            Check.Equal("[E] Talk to Darla", HotbarFormat.PromptWithKeycap("  Talk to Darla ", "E"), "prompt trimmed");
            Check.Equal("[E] Talk to Darla", HotbarFormat.PromptWithKeycap("Talk to Darla"), "default key E");
            Check.Equal("[F] Open", HotbarFormat.PromptWithKeycap("Open", "F"), "custom key");
            Check.Equal("[F] Open", HotbarFormat.PromptWithKeycap("Open", "[F]"), "already bracketed key not doubled");
            Check.Equal("Open", HotbarFormat.PromptWithKeycap("Open", ""), "blank key -> bare prompt");
            Check.Equal("", HotbarFormat.PromptWithKeycap("", "E"), "blank prompt -> ''");
            Check.Equal("", HotbarFormat.PromptWithKeycap("   ", "E"), "whitespace prompt -> ''");
            Check.Equal("", HotbarFormat.PromptWithKeycap(null, "E"), "null prompt -> ''");
            Check.Equal(HudFormat.Prompt("E", "Talk to Darla"), HotbarFormat.PromptWithKeycap("Talk to Darla", "E"), "parity with HudFormat.Prompt('E', ...)");
            Check.Equal(HudFormat.Prompt("F", "Open"), HotbarFormat.PromptWithKeycap("Open", "[F]"), "parity with bracketed HudFormat key");
            Check.Equal("Talk to Darla", HotbarFormat.PromptWithoutKeycap("  Talk to Darla "), "pill text without the keycap prefix");
            Check.Equal("", HotbarFormat.PromptWithoutKeycap("  "), "blank prompt without keycap -> ''");
            Check.Equal(HotbarFormat.PromptWithoutKeycap("Talk to Darla"), HudFormat.Prompt("", "Talk to Darla"), "pill text == HudFormat.Prompt('', prompt)");
        }

        // ------------------------------------------------------------------ 2. mapping + padding + limits (manual stacks)

        private static BottleStock Stack(string productId, int qualityPercent, int count, string tier = null, params string[] ingredients)
        {
            BottleStock s = new BottleStock(productId, ingredients, qualityPercent, count);
            if (tier != null) s.packageTier = tier;
            return s;
        }

        private static List<BottleStock> SampleStacks()
        {
            return new List<BottleStock>
            {
                Stack("herb", 110, 6),
                null,
                Stack("bourbon", 100, 20, PackageTiers.Jar, "chili"),
                Stack("bourbon", 80, 2, PackageTiers.Brick, "mint"),
                Stack("packs", 100, 0),                         // non-positive count -> skipped
                Stack("tabs", 120, 5, PackageTiers.Baggie),
                Stack("pills", 100, 1, "unknown-tone"),         // unknown tier -> loose
                Stack("packs", 100, 3),
                Stack("extra", 100, 1),                         // 8th stack -> no 9th cell (8 cells total)
                Stack("ninth", 100, 1)
            };
        }

        private static void HotbarFormat_Slots_Padding_Truncation_Limits_NoMutation()
        {
            List<BottleStock> stacks = SampleStacks();
            int countBefore = stacks.Count;
            int[] countsBefore = new int[stacks.Count];
            for (int i = 0; i < stacks.Count; i++) countsBefore[i] = stacks[i] != null ? stacks[i].count : -1;
            string[] idsBefore = new string[stacks.Count];
            for (int i = 0; i < stacks.Count; i++) idsBefore[i] = stacks[i] != null ? stacks[i].productId : null;

            Func<string, string> names = delegate(string id)
            {
                if (id == "herb") return "Herb";
                if (id == "bourbon") return "Small-batch bourbon";   // > 10 chars -> truncated
                if (id == "pills") return "House Chip";              // exactly 10 chars -> unchanged
                return null;                                          // -> Title(productId)
            };
            List<HotbarSlot> slots = HotbarFormat.Slots(stacks, names, 8, 20, 120f);
            Check.Equal(8, slots.Count, "exactly 8 cells");
            for (int i = 0; i < slots.Count; i++) Check.Equal(i, slots[i].Index, "slot index " + i);

            HotbarSlot s0 = slots[0];
            Check.False(s0.Empty, "slot 0 filled");
            Check.Equal("herb", s0.ProductId, "slot 0 product");
            Check.Equal("product_herb", s0.IconId, "slot 0 icon id");
            Check.Equal("Herb", s0.Label, "slot 0 label");
            Check.Equal("L", s0.TierShort, "slot 0 tier glyph");
            Check.Equal("loose", s0.PackTier, "slot 0 pack tier");
            Check.Equal(6, s0.Count, "slot 0 count");
            Check.Equal("\u00D76", s0.CountText, "slot 0 count text");
            Check.Equal(110, s0.Quality, "slot 0 quality");
            Check.Near(110f / 120f, s0.Fill01, 1e-5f, "slot 0 fill");
            Check.Equal("cream", s0.TintKey, "slot 0 tint token");
            Check.Equal("green", s0.QualityTintKey, "slot 0 quality tint green (>= 100)");

            HotbarSlot s1 = slots[1]; // the null entry is skipped -> the bourbon jar stack lands in cell 1
            Check.False(s1.Empty, "slot 1 = bourbon jar (null entry skipped)");
            Check.Equal("bourbon", s1.ProductId, "slot 1 product");
            Check.Equal("Small-bat\u2026", s1.Label, "slot 1 label truncated to 10 chars");
            Check.Equal("J", s1.TierShort, "slot 1 jar glyph");
            Check.Equal("jar", s1.PackTier, "slot 1 pack tier");
            Check.Equal("amber", s1.TintKey, "slot 1 jar tint amber");
            Check.Equal(20, s1.Count, "slot 1 count 20");
            Check.Equal("20/20", s1.CountText, "slot 1 full stack -> 20/20");
            Check.Near(100f / 120f, s1.Fill01, 1e-5f, "slot 1 fill 100/120");

            HotbarSlot s2 = slots[2];
            Check.Equal("Br", s2.TierShort, "slot 2 brick glyph Br");
            Check.Equal("red", s2.TintKey, "slot 2 brick tint red");
            Check.Equal("\u00D72", s2.CountText, "slot 2 ×2");
            Check.Near(80f / 120f, s2.Fill01, 1e-5f, "slot 2 fill 80/120");
            Check.Equal("amber", s2.QualityTintKey, "slot 2 quality 80 -> amber bar");

            HotbarSlot s3 = slots[3]; // tabs / baggie
            Check.Equal("tabs", s3.ProductId, "slot 3 product (non-positive packs stack skipped)");
            Check.Equal("Tabs", s3.Label, "slot 3 fallback Title(productId) when the resolver returns null");
            Check.Equal("B", s3.TierShort, "slot 3 baggie glyph B");
            Check.Equal("green", s3.TintKey, "slot 3 baggie tint green");
            Check.Equal("\u00D75", s3.CountText, "slot 3 ×5");
            Check.Near(1f, s3.Fill01, 1e-6f, "slot 3 fill 1.0 (120/120)");

            HotbarSlot s4 = slots[4]; // pills, unknown tier -> loose, label exactly 10 chars
            Check.Equal("House Chip", s4.Label, "10-char label unchanged");
            Check.Equal("loose", s4.PackTier, "unknown tier normalised to loose");
            Check.Equal("L", s4.TierShort, "unknown tier glyph L");
            Check.Equal("cream", s4.TintKey, "unknown tier tint cream");

            HotbarSlot s5 = slots[5];
            Check.Equal("packs", s5.ProductId, "slot 5 packs");
            Check.Equal("Packs", s5.Label, "slot 5 Title('packs')");
            Check.Equal("\u00D73", s5.CountText, "slot 5 ×3");
            HotbarSlot s6 = slots[6];
            Check.Equal("extra", s6.ProductId, "slot 6 extra");
            // 8 stacks with count > 0 in the list -> stack 8 ('ninth') has no cell; cell 7 is the 8th stack
            HotbarSlot s7 = slots[7];
            Check.False(s7.Empty, "slot 7 = the 8th positive stack (ninth), 8 cells total");
            Check.Equal("ninth", s7.ProductId, "slot 7 product");
            Check.Equal(8, slots.Count, "never more than 8 cells");

            // every filled label <= 10 chars
            for (int i = 0; i < slots.Count; i++)
            {
                if (!slots[i].Empty) Check.True(slots[i].Label.Length <= HotbarFormat.LabelMaxChars, "label <= 10 chars at cell " + i + ": " + slots[i].Label);
            }

            // nothing was mutated by the mapping
            Check.Equal(countBefore, stacks.Count, "stack list count unchanged");
            for (int i = 0; i < stacks.Count; i++)
            {
                if (stacks[i] == null) { Check.Equal(-1, countsBefore[i], "null entry still null"); continue; }
                Check.Equal(countsBefore[i], stacks[i].count, "stack count unchanged at " + i);
                Check.Equal(idsBefore[i], stacks[i].productId, "stack product unchanged at " + i);
            }

            // padding / clamping: fewer stacks -> empty cells; hotbarSlots clamps; nulls are safe
            List<HotbarSlot> two = HotbarFormat.Slots(new List<BottleStock> { Stack("herb", 100, 2), Stack("bourbon", 100, 1) }, null, 8);
            Check.Equal(8, two.Count, "2 stacks -> 8 cells");
            Check.False(two[0].Empty, "cell 0 filled");
            Check.False(two[1].Empty, "cell 1 filled");
            for (int i = 2; i < 8; i++)
            {
                Check.True(two[i].Empty, "cell " + i + " empty");
                Check.Equal(i, two[i].Index, "empty cell index " + i);
                Check.Equal("", two[i].ProductId, "empty cell productId ''");
                Check.Equal("", two[i].Label, "empty cell label ''");
                Check.Equal("", two[i].CountText, "empty cell countText ''");
                Check.Equal("", two[i].TierShort, "empty cell tierShort ''");
                Check.Equal("", two[i].TintKey, "empty cell tintKey ''");
                Check.Equal(0, two[i].Count, "empty cell count 0");
                Check.Near(0f, two[i].Fill01, 1e-6f, "empty cell fill 0");
            }
            Check.Equal("Herb", two[0].Label, "null resolver -> Title('herb')");

            Check.Equal(3, HotbarFormat.Slots(new List<BottleStock>(), null, 3).Count, "hotbarSlots 3 -> 3 cells");
            Check.Equal(8, HotbarFormat.Slots(null, null, 0).Count, "null bottles + hotbarSlots 0 -> 8 empty cells");
            Check.Equal(8, HotbarFormat.Slots(null, null, 50).Count, "hotbarSlots 50 clamps to 8");
            Check.Equal(1, HotbarFormat.Slots(null, null, 1).Count, "hotbarSlots 1 -> 1 cell");
            for (int i = 0; i < 8; i++) Check.True(HotbarFormat.Slots(null, null, 8)[i].Empty, "null list -> all empty");
            Check.Equal(0, HotbarFormat.SlotsUsed(null), "SlotsUsed(null) = 0");
            Check.Equal(2, HotbarFormat.SlotsUsed(new List<BottleStock> { Stack("a", 100, 1), null, Stack("b", 100, 0), Stack("c", 100, 4) }), "SlotsUsed counts positive stacks only");
        }

        // ------------------------------------------------------------------ 3. real Core: add -> slots -> take -> clear

        private static void HotbarFormat_RealCore_Add_Add_Take_Clear_Slots()
        {
            GameManager gm = NewGame();
            SetInstance(gm);
            Check.True(HotbarFormat.IsVisible(gm), "real game with state -> visible");
            Check.Equal("0 / 8 slots", HotbarFormat.CapacityLine(gm), "fresh game: 0 / 8 slots");
            List<HotbarSlot> empty = HotbarFormat.Slots(gm);
            Check.Equal(8, empty.Count, "fresh game: 8 cells");
            for (int i = 0; i < 8; i++) Check.True(empty[i].Empty, "fresh game: cell " + i + " empty");

            // two recipes via the real Core: loose herb x6 + bourbon with chili x2
            Check.True(gm.AddProductUnits("herb", 1.0f, null, 6).success, "fixture: AddProductUnits herb x6");
            Check.True(gm.AddBottle(new BottleStock("bourbon", new[] { "chili" }, 100, 2)).success, "fixture: AddBottle bourbon+chili x2");
            Check.Equal(2, gm.State.player.bottles.Count, "two stacks in PlayerProgress.bottles");

            List<HotbarSlot> slots = HotbarFormat.Slots(gm);
            Check.Equal(8, slots.Count, "8 cells");
            Check.False(slots[0].Empty, "cell 0 herb");
            Check.Equal("herb", slots[0].ProductId, "cell 0 productId from the real bottles list");
            Check.Equal("Herb", slots[0].Label, "cell 0 label = catalog displayName 'Herb'");
            Check.Equal("\u00D76", slots[0].CountText, "cell 0 ×6");
            Check.Equal(100, slots[0].Quality, "cell 0 quality 100");
            Check.Equal("L", slots[0].TierShort, "cell 0 loose glyph");
            Check.Near(100f / 120f, slots[0].Fill01, 1e-5f, "cell 0 fill 100/120");
            Check.Equal("green", slots[0].QualityTintKey, "cell 0 green bar");
            Check.False(slots[1].Empty, "cell 1 bourbon (chili)");
            Check.Equal("bourbon", slots[1].ProductId, "cell 1 productId");
            Check.Equal("Bourbon", slots[1].Label, "cell 1 label = catalog displayName 'Bourbon'");
            Check.Equal("\u00D72", slots[1].CountText, "cell 1 ×2");
            for (int i = 2; i < 8; i++) Check.True(slots[i].Empty, "cell " + i + " empty");
            Check.Equal("2 / 8 slots", HotbarFormat.CapacityLine(gm), "2 / 8 slots after two recipes");
            Check.Equal(2, HotbarFormat.SlotsUsed(gm.State.player.bottles), "SlotsUsed 2");

            // packaged stack at the per-slot limit: 20 jars at 80 % quality (different tier/quality -> new slot)
            BottleStock jar = new BottleStock("bourbon", null, 80, 20);
            jar.packageTier = PackageTiers.Jar;
            Check.True(gm.AddBottle(jar).success, "fixture: AddBottle 20 jars at 80 %");
            List<HotbarSlot> three = HotbarFormat.Slots(gm);
            Check.False(three[2].Empty, "cell 2 = jar stack");
            Check.Equal("J", three[2].TierShort, "cell 2 jar glyph");
            Check.Equal("amber", three[2].TintKey, "cell 2 jar tint");
            Check.Equal("20/20", three[2].CountText, "cell 2 full stack -> 20/20");
            Check.Equal(80, three[2].Quality, "cell 2 quality 80");
            Check.Near(80f / 120f, three[2].Fill01, 1e-5f, "cell 2 fill 80/120");
            Check.Equal("amber", three[2].QualityTintKey, "cell 2 amber bar");
            Check.Equal("3 / 8 slots", HotbarFormat.CapacityLine(gm), "3 / 8 slots");
            Check.Equal(8, three.Count, "still 8 cells");

            // consume from the front (real TryTakeBottle): herb 6 -> 5 (×5), still cell 0
            BottleStock taken;
            Check.True(gm.TryTakeBottle(out taken).success, "TryTakeBottle 1");
            Check.Equal("herb", taken.productId, "taken = front stack (herb)");
            List<HotbarSlot> four = HotbarFormat.Slots(gm);
            Check.Equal("\u00D75", four[0].CountText, "after one take: ×5");
            Check.Equal(6, three[0].Count, "previous snapshot unchanged (×6 snapshot kept)");

            // take the remaining 5 herb bottles -> the herb slot is gone, cells repack
            for (int i = 0; i < 5; i++) Check.True(gm.TryTakeBottle(out taken).success, "TryTakeBottle herb " + i);
            List<HotbarSlot> repacked = HotbarFormat.Slots(gm);
            Check.Equal("bourbon", repacked[0].ProductId, "herb gone: cell 0 = bourbon (chili) x2");
            Check.Equal("\u00D72", repacked[0].CountText, "cell 0 ×2");
            Check.Equal("jar", repacked[1].PackTier, "cell 1 = jar stack now");
            Check.Equal("20/20", repacked[1].CountText, "cell 1 20/20");
            for (int i = 2; i < 8; i++) Check.True(repacked[i].Empty, "cell " + i + " empty after repack");
            Check.Equal("2 / 8 slots", HotbarFormat.CapacityLine(gm), "2 / 8 slots after consuming herb");

            // ClearBottles -> all cells empty again
            gm.ClearBottles();
            Check.Equal(0, gm.State.player.bottles.Count, "ClearBottles empties the carried list");
            List<HotbarSlot> cleared = HotbarFormat.Slots(gm);
            for (int i = 0; i < 8; i++) Check.True(cleared[i].Empty, "after ClearBottles: cell " + i + " empty");
            Check.Equal("0 / 8 slots", HotbarFormat.CapacityLine(gm), "0 / 8 slots after ClearBottles");

            // partial add + take-down to exactly 1 cell again
            Check.True(gm.AddBottle(new BottleStock("herb", null, 100, 1)).success, "fixture: 1 plain herb");
            List<HotbarSlot> one = HotbarFormat.Slots(gm);
            Check.Equal("\u00D71", one[0].CountText, "single bottle -> ×1");
            Check.Equal("1 / 8 slots", HotbarFormat.CapacityLine(gm), "1 / 8 slots");

            SetInstance(null);
        }

        // ------------------------------------------------------------------ 4. state replace / collapse / config

        private static void HotbarFormat_RealCore_StateReplace_Collapse_Config()
        {
            // no game manager -> collapsed
            SetInstance(null);
            Check.False(HotbarFormat.IsVisible(null), "null GameManager -> not visible (collapsed)");
            Check.Equal(null, HotbarFormat.Slots((GameManager)null), "null GameManager -> null slots (collapsed)");
            Check.Equal("0 / 8 slots", HotbarFormat.CapacityLine((GameManager)null), "null GameManager -> 0 / 8 slots");

            // GameManager without a state (before NewGame) -> collapsed
            GameManager empty = new GameManager(NewConfig(), NewCatalog());
            SetInstance(empty);
            Check.False(HotbarFormat.IsVisible(empty), "GameManager without State -> not visible");
            Check.Equal(null, HotbarFormat.Slots(empty), "GameManager without State -> null slots");
            Check.Equal("0 / 8 slots", HotbarFormat.CapacityLine(empty), "GameManager without State -> 0 / 8 slots");
            empty.NewGame();
            Check.True(HotbarFormat.IsVisible(empty), "after NewGame -> visible");

            // state replaced: bottles written into the OLD state do not leak into the new one
            GameManager gm = NewGame();
            SetInstance(gm);
            Check.True(gm.AddProductUnits("herb", 1.0f, null, 4).success, "fixture: herb x4 in the first state");
            Check.False(HotbarFormat.Slots(gm)[0].Empty, "first state: cell 0 filled");
            Check.Equal(4, HotbarFormat.Slots(gm)[0].Count, "first state: cell 0 holds the 4 herb bottles");
            WorldState oldState = gm.State;
            gm.NewGame();                                       // state replace (what OnStateReplaced announces)
            Check.False(ReferenceEquals(oldState, gm.State), "NewGame replaced the state object");
            List<HotbarSlot> afterReplace = HotbarFormat.Slots(gm);
            Check.Equal(8, afterReplace.Count, "after state replace: 8 cells");
            for (int i = 0; i < 8; i++) Check.True(afterReplace[i].Empty, "after state replace: cell " + i + " empty (new state's bottles)");
            Check.Equal("0 / 8 slots", HotbarFormat.CapacityLine(gm), "after state replace: 0 / 8 slots");
            Check.Equal(4, oldState.player.bottles.Count > 0 ? oldState.player.bottles[0].count : 0, "old state untouched by the view-model");
            Check.True(gm.AddProductUnits("herb", 1.0f, null, 2).success, "fixture: herb x2 in the new state");
            Check.Equal("\u00D72", HotbarFormat.Slots(gm)[0].CountText, "new state reads its own bottles");

            // config: hotbarSlots 3 -> 3 cells, capacity line "x / 3 slots"; legacy hotbarSlots 0 -> 8 cells
            BalanceConfig cfg = NewConfig();
            cfg.hotbarSlots = 3;
            cfg.itemStackLimit = 5;
            GameManager small = new GameManager(cfg, NewCatalog());
            small.NewGame();
            Check.True(small.AddProductUnits("herb", 1.0f, null, 6).success, "fixture: 6 herb with hotbarSlots 3 / limit 5");
            List<HotbarSlot> three = HotbarFormat.Slots(small);
            Check.Equal(3, three.Count, "hotbarSlots 3 -> 3 display cells");
            Check.Equal("5/5", three[0].CountText, "itemStackLimit 5 -> first stack full 5/5");
            Check.Equal("\u00D71", three[1].CountText, "second stack ×1");
            Check.True(three[2].Empty, "third cell empty");
            Check.Equal("2 / 3 slots", HotbarFormat.CapacityLine(small), "capacity line follows hotbarSlots 3");

            BalanceConfig legacy = NewConfig();
            legacy.hotbarSlots = 0;                              // legacy slot-less mode
            GameManager legacyGm = new GameManager(legacy, NewCatalog());
            legacyGm.NewGame();
            Check.Equal(8, HotbarFormat.Slots(legacyGm).Count, "hotbarSlots 0 (legacy) -> 8 display cells");
            Check.Equal("0 / 8 slots", HotbarFormat.CapacityLine(legacyGm), "legacy capacity line 0 / 8 slots");

            SetInstance(null);
        }

        // ------------------------------------------------------------------ 5. selection rule + keycap badge geometry

        private static void HotbarFormat_NextSelected_And_KeycapBadgeGeometry()
        {
            List<BottleStock> a = new List<BottleStock> { Stack("herb", 100, 5), Stack("bourbon", 100, 2) };
            List<BottleStock> b = new List<BottleStock> { Stack("herb", 100, 6), Stack("bourbon", 100, 2) };   // cell 0 changed
            List<BottleStock> c = new List<BottleStock> { Stack("herb", 100, 6), Stack("bourbon", 100, 4) };   // cell 1 changed
            List<BottleStock> d = new List<BottleStock> { Stack("herb", 100, 6) };                             // only cell 0
            List<HotbarSlot> sa = HotbarFormat.Slots(a, null, 8);
            List<HotbarSlot> sb = HotbarFormat.Slots(b, null, 8);
            List<HotbarSlot> sc = HotbarFormat.Slots(c, null, 8);
            List<HotbarSlot> sd = HotbarFormat.Slots(d, null, 8);
            List<HotbarSlot> se = HotbarFormat.Slots(null, null, 8);                                            // all empty

            Check.Equal(1, HotbarFormat.NextSelected(sa, sa, 1), "no change: keep the selected filled cell (1)");
            Check.Equal(0, HotbarFormat.NextSelected(null, sa, 0), "first refresh: keep 0 (filled)");
            Check.Equal(0, HotbarFormat.NextSelected(sa, sb, 1), "cell 0 count changed -> select 0");
            Check.Equal(1, HotbarFormat.NextSelected(sb, sc, 0), "cell 1 count changed -> select 1");
            Check.Equal(1, HotbarFormat.NextSelected(sc, sd, 1), "cell 1 changed (bourbon removed) -> select 1");
            Check.Equal(0, HotbarFormat.NextSelected(sd, sd, 1), "nothing changed, selected cell 1 is empty -> first filled cell 0");
            Check.Equal(0, HotbarFormat.NextSelected(sd, se, 1), "everything removed -> cell 0 changed -> 0");
            Check.Equal(2, HotbarFormat.NextSelected(se, se, 2), "all empty, nothing changed -> keep clamped selection");
            Check.Equal(7, HotbarFormat.NextSelected(se, se, 99), "selection clamps to the last cell (7) when nothing is filled");
            Check.Equal(0, HotbarFormat.NextSelected(sb, sb, -3), "negative selection clamps to 0");
            List<HotbarSlot> twoOnly = HotbarFormat.Slots(new List<BottleStock> { Stack("herb", 100, 1), Stack("bourbon", 100, 1) }, null, 2);
            Check.Equal(1, HotbarFormat.NextSelected(sa, twoOnly, 1), "slot count changed (8 -> 2): keep 1 when filled");
            Check.Equal(1, HotbarFormat.NextSelected(sa, twoOnly, 7), "slot count changed (8 -> 2): selected 7 clamps to the last cell 1 (filled)");
            Check.Equal(0, HotbarFormat.NextSelected(null, null, 3), "null current -> 0");

            // keycap badge geometry against the shipped HUD_Prompt pill: 720 x 68 at (0, 48), pivot (0.5, 0), anchors (0.5, 0)
            Check.Near(-385f, HotbarFormat.KeycapAnchorX(0f, 720f, 0.5f), 1e-3f, "HUD_Prompt badge x = -385 (left of the 720 pill, 8 px gap, 34 px badge)");
            Check.Near(82f, HotbarFormat.KeycapAnchorY(48f, 68f, 0f), 1e-3f, "HUD_Prompt badge y = 82 (pill vertical centre 48..116)");
            Check.Near(-385f + 17f + 8f, -360f, 1e-3f, "badge right edge meets the pill left edge (gap 8)");
            Check.Near(-15f, HotbarFormat.KeycapAnchorX(10f, 100f, 0f), 1e-3f, "general: anchoredX - pivotX*width - gap - badge/2");
            Check.Near(0f, HotbarFormat.KeycapAnchorY(0f, 40f, 0.5f), 1e-3f, "general: centred pivot -> badge y == pill centre (anchoredY)");
            Check.Near(30f, HotbarFormat.KeycapAnchorY(30f, 40f, 0.5f), 1e-3f, "general: centred pivot -> badge y == pill centre (anchoredY 30)");
            Check.Near(-385f, HotbarFormat.KeycapAnchorX(0f, 720f, 0.5f, 34f, 8f), 1e-3f, "explicit default badge size / gap");
            Check.Near(-390f, HotbarFormat.KeycapAnchorX(0f, 720f, 0.5f, 34f, 13f), 1e-3f, "custom gap");
        }
    }
}
