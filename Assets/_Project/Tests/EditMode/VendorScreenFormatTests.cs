#if UNITY_EDITOR
// UNITY_EDITOR guard (same as PauseMenuFormatTests): VendorScreenFormat lives in
// Scripts/Gameplay/Economy/VendorScreenFormat.cs (namespace Underlord.UI, assembly UL.Gameplay, BCL only).
// Tools/CoreVerifier compiles Tests/EditMode/** engine-free WITHOUT the gameplay assembly, so this
// file is compiled out there; Tools/WarRoomVerifier + Unity's EditMode Test Runner compile it in.
using System.Collections.Generic;
using NUnit.Framework;
using Underlord.UI;

namespace Underlord.Core.Tests
{
    /// <summary>Pure tests for VendorScreenFormat (vendor titles, bulk selector, capacity / affordability, rows, feedback).</summary>
    [TestFixture]
    public class VendorScreenFormatTests
    {
        private static VendorItemOffer Bottle(string id, string name, int cost)
        {
            VendorItemOffer o = new VendorItemOffer();
            o.id = id;
            o.name = name;
            o.isIngredient = false;
            o.unitCost = cost;
            o.quality = 1.0f;
            return o;
        }

        private static VendorItemOffer Ingredient(string id, string name, int cost)
        {
            VendorItemOffer o = new VendorItemOffer();
            o.id = id;
            o.name = name;
            o.isIngredient = true;
            o.unitCost = cost;
            o.quality = 1.0f;
            return o;
        }

        [Test]
        public void Titles_PerKindAndOverride()
        {
            Assert.AreEqual("HARDWARE SUPPLY", VendorScreenFormat.TitleFor("hardware", ""));
            Assert.AreEqual("HARDWARE SUPPLY", VendorScreenFormat.TitleFor("", null));
            Assert.AreEqual("WHOLESALER", VendorScreenFormat.TitleFor("wholesaler", ""));
            Assert.AreEqual("FRONT COUNTER", VendorScreenFormat.TitleFor("front", ""));
            Assert.AreEqual("SUPPLIER", VendorScreenFormat.TitleFor("supplier", ""));
            Assert.AreEqual("SUPPLIER", VendorScreenFormat.TitleFor("whatever", ""));
            Assert.AreEqual("HARDWARE SUPPLY", VendorScreenFormat.TitleFor("  Hardware ", ""));
            Assert.AreEqual("RANDY'S BACK ROOM", VendorScreenFormat.TitleFor("hardware", "RANDY'S BACK ROOM"), "vendorTitle overrides the kind title");
            Assert.AreEqual("hardware", VendorScreenFormat.NormalizeKind(""));
        }

        [Test]
        public void Subtitles_PerKind()
        {
            Assert.AreEqual("Bottles & drink ingredients", VendorScreenFormat.SubtitleFor("hardware"));
            Assert.AreEqual("Bottles & drink ingredients", VendorScreenFormat.SubtitleFor(""), "empty kind defaults to hardware");
            Assert.AreEqual("Bottles & drink ingredients", VendorScreenFormat.SubtitleFor(null));
            Assert.AreEqual("Wholesale stock", VendorScreenFormat.SubtitleFor("wholesaler"));
            Assert.AreEqual("Front stock", VendorScreenFormat.SubtitleFor("front"));
            Assert.AreEqual("Supplies", VendorScreenFormat.SubtitleFor("something"));
        }

        [Test]
        public void BulkSelector_CycleAndLabels()
        {
            Assert.AreEqual(3, VendorScreenFormat.BulkStepCount);
            Assert.AreEqual(3, VendorScreenFormat.BulkCounts.Length);
            Assert.AreEqual(1, VendorScreenFormat.BulkCount(0));
            Assert.AreEqual(5, VendorScreenFormat.BulkCount(1));
            Assert.AreEqual(10, VendorScreenFormat.BulkCount(2));
            Assert.AreEqual(1, VendorScreenFormat.BulkCount(-5), "clamped");
            Assert.AreEqual(10, VendorScreenFormat.BulkCount(99), "clamped");
            Assert.AreEqual(1, VendorScreenFormat.CycleBulk(0, 1));
            Assert.AreEqual(2, VendorScreenFormat.CycleBulk(1, 1));
            Assert.AreEqual(0, VendorScreenFormat.CycleBulk(2, 1), "wraps forward");
            Assert.AreEqual(2, VendorScreenFormat.CycleBulk(0, -1), "wraps back");
            Assert.AreEqual(1, VendorScreenFormat.CycleBulk(1, 0));
            Assert.AreEqual("+1", VendorScreenFormat.BulkLabel(0));
            Assert.AreEqual("+5", VendorScreenFormat.BulkLabel(1));
            Assert.AreEqual("+10", VendorScreenFormat.BulkLabel(2));
            Assert.AreEqual("Bulk ◀ +5 ▶", VendorScreenFormat.BulkLine(1));
        }

        [Test]
        public void RoomFor_AndAffordableUnits()
        {
            Assert.AreEqual(156, VendorScreenFormat.RoomFor(4, 160));
            Assert.AreEqual(0, VendorScreenFormat.RoomFor(160, 160));
            Assert.AreEqual(0, VendorScreenFormat.RoomFor(200, 160), "over the cap -> 0");
            Assert.AreEqual(int.MaxValue, VendorScreenFormat.RoomFor(20, 0), "cap 0 = unlimited");
            Assert.AreEqual(10, VendorScreenFormat.RoomFor(-3, 10), "negative owned clamps to 0 -> full room");
            Assert.AreEqual(0, VendorScreenFormat.RoomFor(12, 10), "over cap clamps to 0");
            Assert.AreEqual(25, VendorScreenFormat.AffordableUnits(5, 125));
            Assert.AreEqual(24, VendorScreenFormat.AffordableUnits(5, 124), "floor");
            Assert.AreEqual(0, VendorScreenFormat.AffordableUnits(5, 4));
            Assert.AreEqual(0, VendorScreenFormat.AffordableUnits(5, -10));
            Assert.AreEqual(int.MaxValue, VendorScreenFormat.AffordableUnits(0, 0), "free item = unlimited");
        }

        [Test]
        public void CapacityStatus_OkTightFull()
        {
            Assert.AreEqual(VendorCapacity.Ok, VendorScreenFormat.CapacityStatus(100, 160, 10));
            Assert.AreEqual(VendorCapacity.Ok, VendorScreenFormat.CapacityStatus(150, 160, 10), "room 10 = bulk 10 -> ok");
            Assert.AreEqual(VendorCapacity.Tight, VendorScreenFormat.CapacityStatus(153, 160, 10), "room 7 < 10");
            Assert.AreEqual(VendorCapacity.Full, VendorScreenFormat.CapacityStatus(160, 160, 1), "no room -> full");
            Assert.AreEqual(VendorCapacity.Full, VendorScreenFormat.CapacityStatus(200, 160, 1));
            Assert.AreEqual(VendorCapacity.Ok, VendorScreenFormat.CapacityStatus(500, 0, 10), "unlimited cap");
        }

        [Test]
        public void CapacityLine_HotbarAndIngredients()
        {
            Assert.AreEqual("Hotbar 4 / 160 — room for 156", VendorScreenFormat.CapacityLine("Hotbar", 4, 160, 10));
            Assert.AreEqual("Hotbar 150 / 160 — room for 10", VendorScreenFormat.CapacityLine("Hotbar", 150, 160, 10));
            Assert.AreEqual("Only room for 7 of 10", VendorScreenFormat.CapacityLine("Hotbar", 153, 160, 10));
            Assert.AreEqual("Only room for 2 of 5", VendorScreenFormat.CapacityLine("Soda", 18, 20, 5));
            Assert.AreEqual("Hotbar full (160 / 160)", VendorScreenFormat.CapacityLine("Hotbar", 160, 160, 1));
            Assert.AreEqual("Soda full (20 / 20)", VendorScreenFormat.CapacityLine("Soda", 20, 20, 1));
            Assert.AreEqual("Soda 4 — no cap", VendorScreenFormat.CapacityLine("Soda", 4, 0, 5));
            Assert.AreEqual("Stock 3 / 10 — room for 7", VendorScreenFormat.CapacityLine("", 3, 10, 5));
            Assert.AreEqual("Hotbar", VendorScreenFormat.CapacityLabel(Bottle("bourbon", "Small-Batch Bourbon", 10)));
            Assert.AreEqual("Soda", VendorScreenFormat.CapacityLabel(Ingredient("soda", "Soda", 5)));
        }

        [Test]
        public void BuildView_BottleTotalsAndFlags()
        {
            VendorItemView ok = VendorScreenFormat.BuildView(Bottle("bourbon", "Small-Batch Bourbon", 10), 4, 160, 2, 500);
            Assert.AreEqual("bourbon", ok.id);
            Assert.AreEqual("Small-Batch Bourbon", ok.name);
            Assert.AreEqual("bourbon", ok.iconId);
            Assert.AreEqual("SMA", ok.glyph);
            Assert.IsFalse(ok.isIngredient);
            Assert.AreEqual(10, ok.unitCost);
            Assert.AreEqual(4, ok.owned);
            Assert.AreEqual(160, ok.cap);
            Assert.AreEqual(2, ok.bulkIndex);
            Assert.AreEqual(10, ok.bulkCount);
            Assert.AreEqual(100, ok.totalCost);
            Assert.IsTrue(ok.affordable);
            Assert.IsTrue(ok.capacityOk);
            Assert.IsTrue(ok.canBuy);
        }

        [Test]
        public void BuildView_IngredientTotalsAndFlags()
        {
            VendorItemView v = VendorScreenFormat.BuildView(Ingredient("soda", "Soda", 5), 18, 20, 1, 100);
            Assert.IsTrue(v.isIngredient);
            Assert.AreEqual(5, v.unitCost);
            Assert.AreEqual(5, v.bulkCount);
            Assert.AreEqual(25, v.totalCost);
            Assert.IsTrue(v.affordable, "wallet 100 >= 25");
            Assert.IsFalse(v.capacityOk, "room 2 (18 of 20) < bulk 5");
            Assert.IsFalse(v.canBuy);
        }

        [Test]
        public void BuildView_UnaffordableAndTightCapacity()
        {
            VendorItemView poor = VendorScreenFormat.BuildView(Ingredient("soda", "Soda", 5), 3, 20, 2, 40);
            Assert.AreEqual(50, poor.totalCost);
            Assert.IsFalse(poor.affordable);
            Assert.IsTrue(poor.capacityOk);
            Assert.IsFalse(poor.canBuy);
            VendorItemView tight = VendorScreenFormat.BuildView(Ingredient("soda", "Soda", 5), 17, 20, 1, 500);
            Assert.AreEqual(5, tight.bulkCount);
            Assert.IsTrue(tight.affordable);
            Assert.IsFalse(tight.capacityOk, "room 3 < 5");
            Assert.IsFalse(tight.canBuy);
            VendorItemView free = VendorScreenFormat.BuildView(Bottle("water", "Water", 0), 0, 10, 1, 0);
            Assert.AreEqual(0, free.totalCost);
            Assert.IsTrue(free.affordable, "free item affordable with an empty wallet");
            Assert.IsTrue(free.canBuy);
            VendorItemView neg = VendorScreenFormat.BuildView(Bottle("x", "X", -7), -2, -1, -3, -50);
            Assert.AreEqual(0, neg.unitCost);
            Assert.AreEqual(0, neg.owned);
            Assert.AreEqual(0, neg.cap);
            Assert.AreEqual(0, neg.bulkIndex);
            Assert.AreEqual(1, neg.bulkCount);
        }

        [Test]
        public void RowLine_SelectedAndFallbacks()
        {
            VendorItemView v1 = VendorScreenFormat.BuildView(Ingredient("soda", "Soda", 5), 3, 20, 1, 100);
            Assert.AreEqual("Soda · $5 · stock 3 / 20", VendorScreenFormat.RowLine(v1, false));
            Assert.AreEqual("> Soda · $5 · stock 3 / 20", VendorScreenFormat.RowLine(v1, true));
            VendorItemView v2 = VendorScreenFormat.BuildView(Bottle("bourbon", "Small-Batch Bourbon", 10), 4, 160, 0, 100);
            Assert.AreEqual("Small-Batch Bourbon · $10 · stock 4 / 160", VendorScreenFormat.RowLine(v2, false));
            VendorItemView v3 = VendorScreenFormat.BuildView(Ingredient("x", "Mystery Dust", 2), 1, 0, 0, 100);
            Assert.AreEqual("Mystery Dust · $2 · stock 1", VendorScreenFormat.RowLine(v3, false), "unlimited cap omits the / cap");
            Assert.AreEqual("", VendorScreenFormat.RowLine(default(VendorItemView), true), "empty name -> empty row");
            Assert.AreEqual("stock 0 / 5", VendorScreenFormat.OwnedLine(-2, 5));
            Assert.AreEqual("stock 7", VendorScreenFormat.OwnedLine(7, 0));
        }

        [Test]
        public void CostAndSummaryLines()
        {
            Assert.AreEqual("$5 × 5 = $25", VendorScreenFormat.CostLine(5, 5, 25));
            Assert.AreEqual("$25 × 10 = $250", VendorScreenFormat.CostLine(25, 10, 250));
            Assert.AreEqual("$0 × 1 = $0", VendorScreenFormat.CostLine(-3, 0, -9));
            Assert.AreEqual("Bulk ×5 · $125 · clean $1,240", VendorScreenFormat.SummaryLine(5, 125, 1240));
            Assert.AreEqual("Bulk ×1 · $5 · clean $0", VendorScreenFormat.SummaryLine(1, 5, -10));
            Assert.AreEqual("Bulk ×5 · $125 · clean $1,240 + dirty $40", VendorScreenFormat.SummaryLine(5, 125, 1240, 40));
            Assert.AreEqual("Bulk ×5 · $125 · clean $1,240", VendorScreenFormat.SummaryLine(5, 125, 1240, 0));
            Assert.AreEqual("Clean $1,240 · Dirty $40", VendorScreenFormat.WalletLine(1240, 40));
            Assert.AreEqual("Clean $0 · Dirty $0", VendorScreenFormat.WalletLine(-1, -2));
        }

        [Test]
        public void Feedback_BoughtAndPartial()
        {
            Assert.AreEqual("Bought 5 × Soda — $25.", VendorScreenFormat.BoughtLine(5, "Soda", 25));
            Assert.AreEqual("Bought 1 × Small-Batch Bourbon — $10.", VendorScreenFormat.BoughtLine(1, "Small-Batch Bourbon", 10));
            Assert.AreEqual("Bought 2 × item — $0.", VendorScreenFormat.BoughtLine(2, "", 0));
            Assert.AreEqual("Bought 3 of 5 — hotbar full.", VendorScreenFormat.PartialLine(3, 5, VendorScreenFormat.ReasonHotbarFull));
            Assert.AreEqual("Bought 3 of 5 — cap reached.", VendorScreenFormat.PartialLine(3, 5, VendorScreenFormat.ReasonCap));
            Assert.AreEqual("Bought 2 of 10 — not enough cash.", VendorScreenFormat.PartialLine(2, 10, VendorScreenFormat.ReasonCash));
            Assert.AreEqual("Bought 3 of 5 — limit reached.", VendorScreenFormat.PartialLine(3, 5, ""));
        }

        [Test]
        public void Feedback_NotEnoughCashAndClosed()
        {
            Assert.AreEqual("Not enough cash — need $125, have $80.", VendorScreenFormat.NotEnoughCashLine(125, 80));
            Assert.AreEqual("Not enough cash — need $5, have $0.", VendorScreenFormat.NotEnoughCashLine(5, -3));
            Assert.AreEqual("Shops are shut — open 08:00 to 18:00.", VendorScreenFormat.ClosedLine(8, 18));
            Assert.AreEqual("Shops are shut — open 09:00 to 17:00.", VendorScreenFormat.ClosedLine(9, 17));
            Assert.AreEqual("Shops are shut — open 08:00 to 18:00.", VendorScreenFormat.ClosedLine(32, 42), "hours wrap mod 24");
            Assert.AreEqual("Hotbar full.", VendorScreenFormat.HotbarFullLine);
            Assert.AreEqual("Ingredient cap reached.", VendorScreenFormat.IngredientCapLine);
            Assert.AreEqual("Not enough clean cash.", VendorScreenFormat.NotEnoughCleanLine);
            Assert.AreEqual("No run active.", VendorScreenFormat.NoRunLine);
            Assert.AreEqual("Nothing for sale.", VendorScreenFormat.NothingForSaleLine);
            Assert.AreEqual("Purchase failed.", VendorScreenFormat.PurchaseFailedLine);
        }

        [Test]
        public void Feedback_NeverLongerThan48()
        {
            Assert.AreEqual(48, VendorScreenFormat.MaxFeedbackLength);
            string bought = VendorScreenFormat.BoughtLine(10, "Extremely Long Imported Tonic Water Name", 1234567);
            Assert.IsTrue(bought.Length <= 48, bought);
            Assert.IsTrue(bought.EndsWith("…", System.StringComparison.Ordinal), bought);
            string cash = VendorScreenFormat.NotEnoughCashLine(1234567, 7654321);
            Assert.IsTrue(cash.Length <= 48, cash);
            string partial = VendorScreenFormat.PartialLine(9, 10, "a very long reason that keeps going and going");
            Assert.IsTrue(partial.Length <= 48, partial);
        }

        [Test]
        public void GlyphAndIconId()
        {
            Assert.AreEqual("soda", VendorScreenFormat.IconIdFor(" soda "));
            Assert.AreEqual("", VendorScreenFormat.IconIdFor(null));
            Assert.AreEqual("SOD", VendorScreenFormat.GlyphFor("soda"));
            Assert.AreEqual("BOU", VendorScreenFormat.GlyphFor("bourbon"));
            Assert.AreEqual("AB", VendorScreenFormat.GlyphFor("ab"));
            Assert.AreEqual("—", VendorScreenFormat.GlyphFor(""));
            Assert.AreEqual("—", VendorScreenFormat.GlyphFor(null));
        }

        [Test]
        public void FirstVisibleRow_WindowAroundSelection()
        {
            Assert.AreEqual(0, VendorScreenFormat.FirstVisibleRow(0, 5, 8), "list shorter than window");
            Assert.AreEqual(0, VendorScreenFormat.FirstVisibleRow(3, 8, 8));
            Assert.AreEqual(0, VendorScreenFormat.FirstVisibleRow(0, 12, 8));
            Assert.AreEqual(0, VendorScreenFormat.FirstVisibleRow(3, 12, 8), "selection near the top stays at 0");
            Assert.AreEqual(1, VendorScreenFormat.FirstVisibleRow(5, 12, 8));
            Assert.AreEqual(4, VendorScreenFormat.FirstVisibleRow(11, 12, 8), "clamped to count - visible");
            Assert.AreEqual(4, VendorScreenFormat.FirstVisibleRow(99, 12, 8));
            Assert.AreEqual(0, VendorScreenFormat.FirstVisibleRow(3, 0, 8));
            Assert.AreEqual(0, VendorScreenFormat.FirstVisibleRow(3, 12, 0));
        }

        [Test]
        public void Truncate_AndConstants()
        {
            Assert.AreEqual("abc", VendorScreenFormat.Truncate("abc", 5));
            Assert.AreEqual("abcd…", VendorScreenFormat.Truncate("abcdef", 5));
            Assert.AreEqual("…", VendorScreenFormat.Truncate("abcdef", 1));
            Assert.AreEqual("", VendorScreenFormat.Truncate("abcdef", 0));
            Assert.AreEqual("", VendorScreenFormat.Truncate(null, 5));
            Assert.AreEqual("[W/S] item · [A/D] bulk · [Enter] buy · [Esc] close", VendorScreenFormat.Hint);
            Assert.AreEqual("[Enter] Buy", VendorScreenFormat.BuyAction);
            Assert.AreEqual("Buy", VendorScreenFormat.BuyButtonLabel);
            Assert.AreEqual(8, VendorScreenFormat.VisibleRows);
            Assert.AreEqual(1, VendorScreenFormat.BulkCount(VendorScreenFormat.BulkDefaultIndex));
        }

        [Test]
        public void BuildView_NullAndDefaultSafety()
        {
            VendorItemView v = VendorScreenFormat.BuildView(default(VendorItemOffer), 0, 0, 0, 0);
            Assert.AreEqual("", v.id);
            Assert.AreEqual("", v.name);
            Assert.AreEqual("—", v.glyph);
            Assert.AreEqual(1, v.bulkCount);
            Assert.AreEqual(0, v.totalCost);
            Assert.IsTrue(v.affordable);
            Assert.IsTrue(v.capacityOk);
            Assert.IsTrue(v.canBuy);
            Assert.AreEqual("", VendorScreenFormat.RowLine(v, true));
        }
    }
}
#endif
