#if UNITY_EDITOR
// UNITY_EDITOR guard (same as VendorScreenFormatTests): InventoryFormat lives in
// Scripts/Gameplay/Economy/InventoryFormat.cs (namespace Underlord.UI, assembly UL.Gameplay,
// BCL only). Tools/CoreVerifier compiles Tests/EditMode/** engine-free WITHOUT the gameplay
// assembly, so this file is compiled out there; Tools/WarRoomVerifier + Unity's EditMode Test
// Runner compile it in.
using System.Collections.Generic;
using NUnit.Framework;
using Underlord.UI;

namespace Underlord.Core.Tests
{
    /// <summary>Pure tests for InventoryFormat ("DUFFEL BAG" screen copy, bottle/ingredient rows, detail lines, slot grid maths).</summary>
    [TestFixture]
    public class InventoryFormatTests
    {
        [Test]
        public void Constants_Copy()
        {
            Assert.AreEqual(8, InventoryFormat.SlotCount);
            Assert.AreEqual(4, InventoryFormat.GridColumns);
            Assert.AreEqual(2, InventoryFormat.GridRows);
            Assert.AreEqual(10, InventoryFormat.IngredientMaxVisible);
            Assert.AreEqual("DUFFEL BAG", InventoryFormat.Title);
            Assert.AreEqual("What you carry", InventoryFormat.Subtitle);
            Assert.AreEqual("BOTTLES — HOTBAR", InventoryFormat.BottlesHeader);
            Assert.AreEqual("MIX-INS", InventoryFormat.MixInsHeader);
            Assert.AreEqual("Close", InventoryFormat.CloseLabel);
            Assert.AreEqual("[WASD] pick · [I/Esc] close", InventoryFormat.Hint);
            Assert.AreEqual("Empty", InventoryFormat.EmptySlotLabel);
            Assert.AreEqual("No bottles yet — the Hardware Store sells the base.", InventoryFormat.EmptyBottlesLine);
            Assert.AreEqual("No mix-ins yet.", InventoryFormat.EmptyMixInsLine);
            Assert.AreEqual("Plain", InventoryFormat.PlainLabel);
            Assert.AreEqual("Mix-ins: none (plain bottle)", InventoryFormat.MixInsNoneLine);
            Assert.AreEqual("Nothing selected", InventoryFormat.EmptyDetailName);
            Assert.AreEqual("Pick a bottle slot to inspect it.", InventoryFormat.EmptyDetailMeta);
            Assert.AreEqual("Empty slot", InventoryFormat.EmptySlotDetailName);
            Assert.AreEqual("No bottle in this hotbar slot.", InventoryFormat.EmptySlotDetailMeta);
            Assert.IsTrue(InventoryFormat.EmptyBottlesLine.Contains("Hardware Store"), "empty bottles line points at the store");
        }

        [Test]
        public void QualityLabel_TierLabel_GlyphAndKeycap()
        {
            Assert.AreEqual("Q120", InventoryFormat.QualityLabel(120));
            Assert.AreEqual("Q100", InventoryFormat.QualityLabel(100));
            Assert.AreEqual("Q80", InventoryFormat.QualityLabel(80));
            Assert.AreEqual("Q0", InventoryFormat.QualityLabel(-5), "negative quality clamps to 0");

            Assert.AreEqual("green", InventoryFormat.QualityTone(120), "above standard -> green");
            Assert.AreEqual("green", InventoryFormat.QualityTone(101));
            Assert.AreEqual("cream", InventoryFormat.QualityTone(100), "standard -> cream");
            Assert.AreEqual("muted", InventoryFormat.QualityTone(80), "below standard -> muted");
            Assert.AreEqual("", InventoryFormat.QualityTone(0), "no quality -> no tone");

            Assert.AreEqual("Loose", InventoryFormat.TierLabel("loose"));
            Assert.AreEqual("Baggie", InventoryFormat.TierLabel("baggie"));
            Assert.AreEqual("Jar", InventoryFormat.TierLabel("JAR"));
            Assert.AreEqual("Brick", InventoryFormat.TierLabel(" brick "));
            Assert.AreEqual("Loose", InventoryFormat.TierLabel(""));
            Assert.AreEqual("Loose", InventoryFormat.TierLabel(null));
            Assert.AreEqual("Loose", InventoryFormat.TierLabel("nope"));

            Assert.AreEqual("SOD", InventoryFormat.GlyphFor("Soda"));
            Assert.AreEqual("SMA", InventoryFormat.GlyphFor("  small-batch bourbon"));
            Assert.AreEqual("—", InventoryFormat.GlyphFor(""));
            Assert.AreEqual("—", InventoryFormat.GlyphFor(null));

            Assert.AreEqual("1", InventoryFormat.Keycap(0));
            Assert.AreEqual("8", InventoryFormat.Keycap(7));
            Assert.AreEqual("", InventoryFormat.Keycap(-1));
            Assert.AreEqual("", InventoryFormat.Keycap(8));
        }

        [Test]
        public void BottleRow_PlainAndMixed()
        {
            InventoryBottleRow mixed = InventoryFormat.MakeBottleRow(0, "bourbon", "Small-Batch Bourbon", 120, "loose",
                new List<string> { "Energy Drink", "Hot Sauce" }, 3, true);
            Assert.AreEqual(0, mixed.slot);
            Assert.IsFalse(mixed.isEmpty);
            Assert.AreEqual("bourbon", mixed.productId);
            Assert.AreEqual("bourbon", mixed.iconId, "bottle icon id = product id");
            Assert.AreEqual("Small-Batch Bourbon", mixed.name);
            Assert.AreEqual("SMA", mixed.glyph);
            Assert.AreEqual(120, mixed.qualityPercent);
            Assert.AreEqual("Q120", mixed.qualityLabel);
            Assert.AreEqual("green", mixed.qualityTone);
            Assert.AreEqual("Loose", mixed.tierLabel);
            Assert.AreEqual(2, mixed.ingredientCount);
            Assert.AreEqual("2 mix-ins", mixed.mixInSummary);
            Assert.AreEqual(3, mixed.count);
            Assert.AreEqual("×3", mixed.countText);
            Assert.AreEqual("×3 · 2 mix-ins", mixed.metaLine);
            Assert.IsTrue(mixed.isSelected);

            InventoryBottleRow plain = InventoryFormat.MakeBottleRow(3, "bourbon", "Small-Batch Bourbon", 100, "brick", null, 1, false);
            Assert.AreEqual("Q100", plain.qualityLabel);
            Assert.AreEqual("cream", plain.qualityTone);
            Assert.AreEqual("Brick", plain.tierLabel);
            Assert.AreEqual(0, plain.ingredientCount);
            Assert.AreEqual("Plain", plain.mixInSummary);
            Assert.AreEqual("×1", plain.countText);
            Assert.AreEqual("×1 · Plain", plain.metaLine);
            Assert.IsFalse(plain.isSelected);
            Assert.AreEqual(3, plain.slot);

            InventoryBottleRow one = InventoryFormat.MakeBottleRow(1, "rye", "Rye", 80, null, new List<string> { "Hot Sauce" }, 2, false);
            Assert.AreEqual("muted", one.qualityTone);
            Assert.AreEqual("1 mix-in", one.mixInSummary, "singular mix-in");
            Assert.AreEqual("×2 · 1 mix-in", one.metaLine);
            Assert.AreEqual("Loose", one.tierLabel);

            // fallbacks: empty name -> id -> "Bottle"; unknown quality -> no badge; slot clamps
            InventoryBottleRow nameless = InventoryFormat.MakeBottleRow(99, "rye", "   ", 0, "", new List<string> { "", "  " }, 0, false);
            Assert.AreEqual("rye", nameless.name);
            Assert.AreEqual(7, nameless.slot, "slot clamps to 7");
            Assert.AreEqual("", nameless.qualityLabel);
            Assert.AreEqual("", nameless.qualityTone);
            Assert.AreEqual("Plain", nameless.mixInSummary, "blank ingredient names do not count");
            Assert.AreEqual("", nameless.countText, "zero count -> no count text");
            Assert.AreEqual("Plain", nameless.metaLine);
            InventoryBottleRow blank = InventoryFormat.MakeBottleRow(-4, "", "", 100, "loose", null, 1, false);
            Assert.AreEqual("Bottle", blank.name);
            Assert.AreEqual(0, blank.slot, "negative slot clamps to 0");
        }

        [Test]
        public void EmptySlotRow()
        {
            InventoryBottleRow empty = InventoryFormat.EmptyBottleRow(5, true);
            Assert.AreEqual(5, empty.slot);
            Assert.IsTrue(empty.isEmpty);
            Assert.AreEqual("Empty", empty.name);
            Assert.AreEqual("", empty.productId);
            Assert.AreEqual("", empty.iconId);
            Assert.AreEqual("", empty.qualityLabel);
            Assert.AreEqual("", empty.qualityTone);
            Assert.AreEqual("", empty.metaLine);
            Assert.AreEqual("", empty.countText);
            Assert.AreEqual(0, empty.count);
            Assert.IsTrue(empty.isSelected);
            Assert.AreEqual(7, InventoryFormat.EmptyBottleRow(42, false).slot);
            Assert.AreEqual(0, InventoryFormat.EmptyBottleRow(-1, false).slot);
        }

        [Test]
        public void IngredientRow_AndOverflow()
        {
            InventoryIngredientRow r = InventoryFormat.MakeIngredientRow("energy_drink", "Energy Drink", 6, 20);
            Assert.AreEqual("energy_drink", r.id);
            Assert.AreEqual("energy_drink", r.iconId);
            Assert.AreEqual("Energy Drink", r.name);
            Assert.AreEqual("ENE", r.glyph);
            Assert.AreEqual(6, r.count);
            Assert.AreEqual(20, r.cap);
            Assert.AreEqual("×6", r.countText);
            Assert.AreEqual("6 / 20", r.stockText);
            Assert.AreEqual("Energy Drink ×6 / 20", r.rowLine);
            InventoryIngredientRow uncapped = InventoryFormat.MakeIngredientRow("hot_sauce", "", 3, 0);
            Assert.AreEqual("hot_sauce", uncapped.name, "missing name falls back to the id");
            Assert.AreEqual("×3", uncapped.stockText, "no cap -> just the count");
            Assert.AreEqual("hot_sauce ×3", uncapped.rowLine);
            InventoryIngredientRow neg = InventoryFormat.MakeIngredientRow("x", "X", -2, -5);
            Assert.AreEqual(0, neg.count);
            Assert.AreEqual(0, neg.cap);
            Assert.AreEqual("×0", neg.countText);

            Assert.AreEqual("+3 more", InventoryFormat.IngredientMoreLine(3));
            Assert.AreEqual("+0 more", InventoryFormat.IngredientMoreLine(-1));
            Assert.AreEqual(0, InventoryFormat.IngredientHidden(4, 10), "fits: no overflow");
            Assert.AreEqual(0, InventoryFormat.IngredientHidden(10, 10), "exactly 10 fits");
            Assert.AreEqual(2, InventoryFormat.IngredientHidden(11, 10), "11 -> 9 rows + +2 more");
            Assert.AreEqual(3, InventoryFormat.IngredientHidden(12, 10), "12 -> 9 rows + +3 more");
            Assert.AreEqual(0, InventoryFormat.IngredientHidden(12, 0), "no limit");
            Assert.AreEqual(0, InventoryFormat.IngredientHidden(0, 10));
        }

        [Test]
        public void HeaderLines()
        {
            Assert.AreEqual("2 / 8 hotbar slots · 6 bottles · 12 mix-ins", InventoryFormat.CapacityLine(2, 8, 6, 12));
            Assert.AreEqual("1 / 8 hotbar slots · 1 bottle · 0 mix-ins", InventoryFormat.CapacityLine(1, 8, 1, 0));
            Assert.AreEqual("0 / 8 hotbar slots · 0 bottles · 0 mix-ins", InventoryFormat.CapacityLine(0, 8, 0, 0));
            Assert.AreEqual("0 / 8 hotbar slots · 0 bottles · 0 mix-ins", InventoryFormat.CapacityLine(-3, 8, -1, -2), "negative counts clamp");

            Assert.AreEqual("Clean $1,240 · Dirty $40", InventoryFormat.WalletLine(1240, 40));
            Assert.AreEqual("Clean $0 · Dirty $0", InventoryFormat.WalletLine(-5, -1));
        }

        [Test]
        public void DetailLines()
        {
            Assert.AreEqual("Loose · Q120 · Effect: Neon Glow · Worth $26",
                InventoryFormat.DetailMetaLine("Loose", 120, "Neon Glow", 26));
            Assert.AreEqual("Brick · Q100 · Worth $180", InventoryFormat.DetailMetaLine("Brick", 100, "", 180), "no effect name -> dropped");
            Assert.AreEqual("Loose · Q80", InventoryFormat.DetailMetaLine("Loose", 80, "", -1), "worth <= 0 -> dropped");
            Assert.AreEqual("Effect: Hoppy", InventoryFormat.DetailMetaLine("", 0, "Hoppy", 0));
            Assert.AreEqual("", InventoryFormat.DetailMetaLine("", 0, "", 0), "nothing known -> empty");

            Assert.AreEqual("Mix-ins: Energy Drink ×1 · Hot Sauce ×1",
                InventoryFormat.DetailMixInsLine(new List<string> { "Energy Drink ×1", "Hot Sauce ×1" }));
            Assert.AreEqual("Mix-ins: Energy Drink ×1", InventoryFormat.DetailMixInsLine(new List<string> { "  Energy Drink ×1  ", "", null }));
            Assert.AreEqual("Mix-ins: none (plain bottle)", InventoryFormat.DetailMixInsLine(null));
            Assert.AreEqual("Mix-ins: none (plain bottle)", InventoryFormat.DetailMixInsLine(new List<string>()));

            Assert.AreEqual("In the bag: ×3", InventoryFormat.DetailCountLine(3));
            Assert.AreEqual("In the bag: ×0", InventoryFormat.DetailCountLine(-2));
        }

        [Test]
        public void SlotGrid_MoveAndClamp()
        {
            // 4 x 2 grid: dx moves +-1 (clamped), dy moves +-4 (clamped), negative start -> slot 0 first.
            Assert.AreEqual(1, InventoryFormat.MoveSlot(0, 1, 0));
            Assert.AreEqual(0, InventoryFormat.MoveSlot(0, -1, 0), "left edge clamps");
            Assert.AreEqual(4, InventoryFormat.MoveSlot(0, 0, 1), "down = +4 (same column, row 2)");
            Assert.AreEqual(5, InventoryFormat.MoveSlot(1, 0, 1));
            Assert.AreEqual(7, InventoryFormat.MoveSlot(3, 0, 1));
            Assert.AreEqual(3, InventoryFormat.MoveSlot(7, 0, -1), "up = -4");
            Assert.AreEqual(7, InventoryFormat.MoveSlot(7, 1, 0), "right edge clamps");
            Assert.AreEqual(7, InventoryFormat.MoveSlot(7, 0, 1), "bottom row clamps");
            Assert.AreEqual(0, InventoryFormat.MoveSlot(-1, 0, -1), "no selection + up -> clamps to slot 0");
            Assert.AreEqual(1, InventoryFormat.MoveSlot(-1, 1, 0), "no selection + right -> slot 0 + 1");
            Assert.AreEqual(2, InventoryFormat.MoveSlot(2, 0, 0), "no move keeps the slot");
            Assert.AreEqual(0, InventoryFormat.MoveSlot(99, -1, 0) - 6, "out-of-range start clamps to 7 then moves to 6");
            Assert.AreEqual(-1, InventoryFormat.MoveSlot(0, 0, 0, 0), "no slots -> -1");

            Assert.AreEqual(-1, InventoryFormat.ClampSelection(0, 0));
            Assert.AreEqual(-1, InventoryFormat.ClampSelection(-1, 8));
            Assert.AreEqual(0, InventoryFormat.ClampSelection(0, 8));
            Assert.AreEqual(5, InventoryFormat.ClampSelection(5, 8));
            Assert.AreEqual(7, InventoryFormat.ClampSelection(99, 8));
        }

        [Test]
        public void SlotGrid_MoveHorizontalAndVerticalEdges()
        {
            // horizontal: +-1 along the row-major list, clamped at slots 0 and 7
            Assert.AreEqual(2, InventoryFormat.MoveSlot(1, 1, 0));
            Assert.AreEqual(3, InventoryFormat.MoveSlot(4, -1, 0));
            Assert.AreEqual(2, InventoryFormat.MoveSlot(3, -1, 0), "row wrap is linear (slot 3 left -> slot 2)");
            Assert.AreEqual(4, InventoryFormat.MoveSlot(3, 1, 0));
            Assert.AreEqual(7, InventoryFormat.MoveSlot(4, 0, 1), "slot 4 down = 4 + 4 = 8 -> clamps to 7");
            Assert.AreEqual(1, InventoryFormat.MoveSlot(5, 0, -1));
            Assert.AreEqual(5, InventoryFormat.MoveSlot(1, 0, 1));
            Assert.AreEqual(2, InventoryFormat.MoveSlot(6, 0, -1), "slot 6 up -> slot 2");
            // dx wins over dy when both are given
            Assert.AreEqual(1, InventoryFormat.MoveSlot(0, 1, 1));
            // dy only applies ±GridColumns
            Assert.AreEqual(7, InventoryFormat.MoveSlot(3, 0, 1));
            Assert.AreEqual(0, InventoryFormat.MoveSlot(-5, 0, 0));
        }

        [Test]
        public void SelectionClamp_Bounds()
        {
            Assert.AreEqual(-1, InventoryFormat.ClampSelection(3, -2), "negative slot count -> nothing selectable");
            Assert.AreEqual(-1, InventoryFormat.ClampSelection(-4, 8), "negative selection -> none");
            Assert.AreEqual(7, InventoryFormat.ClampSelection(8, 8), "slot 8 does not exist -> clamps to 7");
            Assert.AreEqual(3, InventoryFormat.ClampSelection(3, 4), "slot 3 may be an empty slot past the stacks");
            Assert.AreEqual(0, InventoryFormat.ClampSelection(0, 1));
        }

        [Test]
        public void DetailMetaLine_PartialParts()
        {
            Assert.AreEqual("Jar · Q100 · Effect: Big Head · Worth $1,000", InventoryFormat.DetailMetaLine("Jar", 100, "Big Head", 1000));
            Assert.AreEqual("Loose", InventoryFormat.DetailMetaLine("Loose", 0, "", 0));
            Assert.AreEqual("Q120", InventoryFormat.DetailMetaLine("", 120, "", 0));
            Assert.AreEqual("Worth $5", InventoryFormat.DetailMetaLine("", 0, null, 5));
            Assert.AreEqual("Effect: Hoppy · Worth $12", InventoryFormat.DetailMetaLine(null, 0, "  Hoppy ", 12));
            Assert.AreEqual("", InventoryFormat.DetailMetaLine(null, -3, "   ", 0));
        }

        [Test]
        public void DetailMixInsLine_PlainAndCleaned()
        {
            Assert.AreEqual("Mix-ins: none (plain bottle)", InventoryFormat.DetailMixInsLine(new List<string>()));
            Assert.AreEqual("Mix-ins: none (plain bottle)", InventoryFormat.DetailMixInsLine(new List<string> { "", "   " }));
            Assert.AreEqual("Mix-ins: Energy Drink ×1", InventoryFormat.DetailMixInsLine(new List<string> { "Energy Drink ×1" }));
            Assert.AreEqual("Mix-ins: Chili Honey ×1 · Hot Sauce ×1 · Pickle Juice ×1",
                InventoryFormat.DetailMixInsLine(new List<string> { "Chili Honey ×1", "Hot Sauce ×1", "Pickle Juice ×1" }));
            Assert.AreEqual("In the bag: ×12", InventoryFormat.DetailCountLine(12));
        }

        [Test]
        public void CapacityLine_PluralisationAndClamp()
        {
            Assert.AreEqual("1 / 8 hotbar slots · 2 bottles · 1 mix-ins", InventoryFormat.CapacityLine(1, 8, 2, 1));
            Assert.AreEqual("8 / 8 hotbar slots · 160 bottles · 40 mix-ins", InventoryFormat.CapacityLine(8, 8, 160, 40));
            Assert.AreEqual("0 / 0 hotbar slots · 0 bottles · 0 mix-ins", InventoryFormat.CapacityLine(0, 0, 0, 0));
            Assert.AreEqual("Clean $1,000 · Dirty $0", InventoryFormat.WalletLine(1000, 0));
            Assert.AreEqual("Clean $0 · Dirty $1,250", InventoryFormat.WalletLine(0, 1250));
        }

        [Test]
        public void Rows_FallbacksAndEmptySlots()
        {
            InventoryBottleRow fallback = InventoryFormat.MakeBottleRow(2, "", "", 100, "loose", new List<string>(), 1, false);
            Assert.AreEqual("Bottle", fallback.name, "no product id and no name -> Bottle");
            Assert.AreEqual("BOT", fallback.glyph);
            Assert.AreEqual("", fallback.productId);
            Assert.AreEqual("", fallback.iconId);
            Assert.AreEqual("×1 · Plain", fallback.metaLine);
            InventoryBottleRow slot7 = InventoryFormat.MakeBottleRow(7, "rye", "Rye", 100, "loose", null, 20, true);
            Assert.AreEqual(7, slot7.slot);
            Assert.AreEqual("×20 · Plain", slot7.metaLine);
            Assert.IsTrue(slot7.isSelected);
            InventoryBottleRow empty = InventoryFormat.EmptyBottleRow(3, false);
            Assert.AreEqual("Empty", empty.name);
            Assert.IsTrue(empty.isEmpty);
            Assert.AreEqual(3, empty.slot);
        }

        [Test]
        public void IngredientRow_StockAndOverflowCopy()
        {
            InventoryIngredientRow a = InventoryFormat.MakeIngredientRow("hot_sauce", "Hot Sauce", 20, 20);
            Assert.AreEqual("HOT", a.glyph);
            Assert.AreEqual("×20", a.countText);
            Assert.AreEqual("20 / 20", a.stockText);
            Assert.AreEqual("Hot Sauce ×20 / 20", a.rowLine);
            InventoryIngredientRow b = InventoryFormat.MakeIngredientRow("pickle_juice", "Pickle Juice", 1, 5);
            Assert.AreEqual("×1", b.countText);
            Assert.AreEqual("1 / 5", b.stockText);
            Assert.AreEqual("Pickle Juice ×1 / 5", b.rowLine);
            Assert.AreEqual("+1 more", InventoryFormat.IngredientMoreLine(1));
            Assert.AreEqual(2, InventoryFormat.IngredientHidden(11, 10));
            Assert.AreEqual(0, InventoryFormat.IngredientHidden(9, 10));
        }
    }
}
#endif
