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
    /// <summary>Pure tests for VendorScreenFormat (vendor titles, bulk selector, capacity / affordability, rows, feedback, paged 5x3 grid, cell copy, inventory).</summary>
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
            Assert.AreEqual("[WASD] pick · [Q/Tab] page · [Z/X] bulk · [Enter/Click] buy · [Esc/E] close", VendorScreenFormat.Hint);
            Assert.IsTrue(VendorScreenFormat.Hint.Length <= 78, "hint fits one line: " + VendorScreenFormat.Hint.Length);
            Assert.AreEqual("Plain", VendorScreenFormat.PlainLabel);
            Assert.AreEqual("added to Hotbar", VendorScreenFormat.WhereHotbar);
            Assert.AreEqual("added to Mix-ins", VendorScreenFormat.WhereMixIns);
            Assert.AreEqual("[Enter] Buy", VendorScreenFormat.BuyAction);
            Assert.AreEqual("Buy", VendorScreenFormat.BuyButtonLabel);
            Assert.AreEqual(15, VendorScreenFormat.VisibleRows);
            Assert.AreEqual(5, VendorScreenFormat.GridColumns);
            Assert.AreEqual(3, VendorScreenFormat.GridRows);
            Assert.AreEqual(15, VendorScreenFormat.PageSize);
            Assert.AreEqual(26, VendorScreenFormat.MaxCellTitleLength);
            Assert.AreEqual(8, VendorScreenFormat.InventoryMaxLines);
            Assert.AreEqual("YOUR INVENTORY", VendorScreenFormat.InventoryTitle);
            Assert.AreEqual("Empty — nothing bought yet.", VendorScreenFormat.InventoryEmptyLine);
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

        // ------------------------------------------------------------------ paged 5 x 3 grid + cell copy + inventory

        [Test]
        public void Pages_PageMathAndCellMapping()
        {
            Assert.AreEqual(1, VendorScreenFormat.PageCount(0));
            Assert.AreEqual(1, VendorScreenFormat.PageCount(-3));
            Assert.AreEqual(1, VendorScreenFormat.PageCount(1));
            Assert.AreEqual(1, VendorScreenFormat.PageCount(15));
            Assert.AreEqual(2, VendorScreenFormat.PageCount(16));
            Assert.AreEqual(3, VendorScreenFormat.PageCount(45));
            Assert.AreEqual(4, VendorScreenFormat.PageCount(46));
            Assert.AreEqual(0, VendorScreenFormat.PageFor(-1));
            Assert.AreEqual(0, VendorScreenFormat.PageFor(0));
            Assert.AreEqual(0, VendorScreenFormat.PageFor(14));
            Assert.AreEqual(1, VendorScreenFormat.PageFor(15));
            Assert.AreEqual(2, VendorScreenFormat.PageFor(44));
            Assert.AreEqual(3, VendorScreenFormat.PageFor(45));
            Assert.AreEqual(0, VendorScreenFormat.ClampIndex(-4, 45));
            Assert.AreEqual(44, VendorScreenFormat.ClampIndex(99, 45));
            Assert.AreEqual(0, VendorScreenFormat.ClampIndex(7, 0), "empty list clamps to 0");
            Assert.AreEqual(0, VendorScreenFormat.ClampPage(-2, 45));
            Assert.AreEqual(2, VendorScreenFormat.ClampPage(9, 45));
            Assert.AreEqual(0, VendorScreenFormat.PageStart(0, 45));
            Assert.AreEqual(15, VendorScreenFormat.PageStart(1, 45));
            Assert.AreEqual(30, VendorScreenFormat.PageStart(2, 45));
            Assert.AreEqual(0, VendorScreenFormat.PageStart(5, 0));
            Assert.AreEqual(0, VendorScreenFormat.SlotFor(0));
            Assert.AreEqual(14, VendorScreenFormat.SlotFor(14));
            Assert.AreEqual(0, VendorScreenFormat.SlotFor(15));
            Assert.AreEqual(14, VendorScreenFormat.SlotFor(44));
            Assert.AreEqual(0, VendorScreenFormat.SlotFor(-3));
            Assert.AreEqual(0, VendorScreenFormat.CellOfferIndex(0, 0, 45));
            Assert.AreEqual(14, VendorScreenFormat.CellOfferIndex(0, 14, 45));
            Assert.AreEqual(15, VendorScreenFormat.CellOfferIndex(1, 0, 45));
            Assert.AreEqual(44, VendorScreenFormat.CellOfferIndex(2, 14, 45));
            Assert.AreEqual(-1, VendorScreenFormat.CellOfferIndex(2, 4, 34), "partial last page: empty cell");
            Assert.AreEqual(33, VendorScreenFormat.CellOfferIndex(2, 3, 34));
            Assert.AreEqual(-1, VendorScreenFormat.CellOfferIndex(0, -1, 45));
            Assert.AreEqual(-1, VendorScreenFormat.CellOfferIndex(0, 15, 45));
            Assert.AreEqual(-1, VendorScreenFormat.CellOfferIndex(0, 0, 0), "empty list has no offer cells");
        }

        [Test]
        public void PageText_FormatAndClamp()
        {
            Assert.AreEqual("Page 1 / 3 · 45 items", VendorScreenFormat.PageText(1, 3, 45));
            Assert.AreEqual("Page 2 / 3 · 45 items", VendorScreenFormat.PageText(2, 3, 45));
            Assert.AreEqual("Page 3 / 3 · 45 items", VendorScreenFormat.PageText(9, 3, 45), "page clamped high");
            Assert.AreEqual("Page 1 / 3 · 45 items", VendorScreenFormat.PageText(-4, 3, 45), "page clamped low");
            Assert.AreEqual("Page 1 / 1 · 1 item", VendorScreenFormat.PageText(1, 1, 1), "singular item");
            Assert.AreEqual("Page 1 / 1 · 0 items", VendorScreenFormat.PageText(0, 0, 0), "empty list");
            Assert.AreEqual("Page 1 / 1 · 0 items", VendorScreenFormat.PageText(1, 1, -5));
        }

        [Test]
        public void GridMove_HorizontalLinearClamp()
        {
            // 45 offers = 3 pages of 15 (5 x 3)
            Assert.AreEqual(1, VendorScreenFormat.GridMove(0, 1, 0, 45));
            Assert.AreEqual(0, VendorScreenFormat.GridMove(0, -1, 0, 45), "clamps at the first offer");
            Assert.AreEqual(5, VendorScreenFormat.GridMove(4, 1, 0, 45), "row end crosses to the next row");
            Assert.AreEqual(15, VendorScreenFormat.GridMove(14, 1, 0, 45), "last cell of a page crosses to the next page");
            Assert.AreEqual(14, VendorScreenFormat.GridMove(15, -1, 0, 45), "first cell of a page crosses back");
            Assert.AreEqual(44, VendorScreenFormat.GridMove(44, 1, 0, 45), "clamps at the last offer");
            Assert.AreEqual(7, VendorScreenFormat.GridMove(7, 0, 0, 45), "no move keeps the selection");
            Assert.AreEqual(0, VendorScreenFormat.GridMove(3, 1, 0, 0), "empty list");
            Assert.AreEqual(3, VendorScreenFormat.GridMove(3, 1, 0, 4), "clamps to count-1");
            Assert.AreEqual(3, VendorScreenFormat.GridMove(99, 1, 0, 4), "input clamped first");
            Assert.AreEqual(1, VendorScreenFormat.GridMove(0, 1, 0, 20, 4, 8), "generic 4 x 2 grid: dx +1");
            Assert.AreEqual(8, VendorScreenFormat.GridMove(7, 1, 0, 20, 4, 8), "generic grid: last cell of page 0 -> page 1 first");
        }

        [Test]
        public void GridMove_VerticalWrapsWithinPage()
        {
            // 45 offers = 3 pages of 15 (5 columns x 3 rows)
            Assert.AreEqual(5, VendorScreenFormat.GridMove(0, 0, 1, 45));
            Assert.AreEqual(10, VendorScreenFormat.GridMove(5, 0, 1, 45));
            Assert.AreEqual(0, VendorScreenFormat.GridMove(10, 0, 1, 45), "down from the last row wraps to the top row of the page");
            Assert.AreEqual(10, VendorScreenFormat.GridMove(0, 0, -1, 45), "up from the top row wraps to the last row of the page");
            Assert.AreEqual(5, VendorScreenFormat.GridMove(10, 0, -1, 45));
            Assert.AreEqual(20, VendorScreenFormat.GridMove(15, 0, 1, 45), "page 1 stays on page 1");
            Assert.AreEqual(37, VendorScreenFormat.GridMove(32, 0, 1, 45), "same column kept");
            Assert.AreEqual(32, VendorScreenFormat.GridMove(42, 0, 1, 45), "page 2 wraps inside page 2");
            Assert.AreEqual(35, VendorScreenFormat.GridMove(40, 0, -1, 45), "wrap keeps column 0 on page 2 (row 2 -> row 1 = slot 5)");
            Assert.AreEqual(30, VendorScreenFormat.GridMove(35, 0, -1, 45), "row 1 -> row 0 = first offer of page 2");
            Assert.AreEqual(34, VendorScreenFormat.GridMove(45, 0, 1, 45));
            // partial last page: count 34 -> page 2 holds slots 0..3 (indices 30..33)
            Assert.AreEqual(33, VendorScreenFormat.GridMove(30, 0, -1, 34), "missing cell on a partial page clamps to the last offer on that page");
            Assert.AreEqual(33, VendorScreenFormat.GridMove(30, 0, 1, 34));
            Assert.AreEqual(33, VendorScreenFormat.GridMove(31, 0, 1, 34), "col 1 row 0 -> col 1 row 1 = index 36 missing -> clamps to 33");
            // generic 4 x 2 grid
            Assert.AreEqual(0, VendorScreenFormat.GridMove(4, 0, 1, 20, 4, 8), "generic 4 x 2: row 1 wraps to row 0");
            Assert.AreEqual(4, VendorScreenFormat.GridMove(0, 0, 1, 20, 4, 8));
            Assert.AreEqual(12, VendorScreenFormat.GridMove(8, 0, -1, 20, 4, 8), "page 1 col 0 row 0 -> row 1 = 12");
        }

        [Test]
        public void CellCopy_TitlePriceOwnedKind()
        {
            VendorItemView b = VendorScreenFormat.BuildView(Bottle("bourbon", "Small-Batch Bourbon", 10), 3, 160, 0, 100);
            Assert.AreEqual("Small-Batch Bourbon", VendorScreenFormat.CellTitle(b), "19 chars fits 26");
            Assert.AreEqual("$10", VendorScreenFormat.PriceLine(b));
            Assert.AreEqual("3/160", VendorScreenFormat.OwnedTag(b));
            Assert.AreEqual("BOTTLE", VendorScreenFormat.KindTag(false));
            Assert.AreEqual("Bottle · base stock", VendorScreenFormat.KindLine(false));
            Assert.AreEqual("Owned 3 / 160", VendorScreenFormat.DetailOwnedLine(b));

            VendorItemView i = VendorScreenFormat.BuildView(Ingredient("hot_sauce", "Hot Sauce", 4), 0, 20, 0, 100);
            Assert.AreEqual("$4", VendorScreenFormat.PriceLine(i));
            Assert.AreEqual("0/20", VendorScreenFormat.OwnedTag(i), "capped items always show owned/cap");
            Assert.AreEqual("MIX-IN", VendorScreenFormat.KindTag(true));
            Assert.AreEqual("Mix-in ingredient", VendorScreenFormat.KindLine(true));
            Assert.AreEqual("Owned 0 / 20", VendorScreenFormat.DetailOwnedLine(i));

            VendorItemView uncapped = VendorScreenFormat.BuildView(Ingredient("herb", "Heartland Green", 8), 0, 0, 0, 100);
            Assert.AreEqual("", VendorScreenFormat.OwnedTag(uncapped), "uncapped + unowned = no tag");
            Assert.AreEqual("Owned 0", VendorScreenFormat.DetailOwnedLine(uncapped));
            VendorItemView uncappedOwned = VendorScreenFormat.BuildView(Ingredient("herb", "Heartland Green", 8), 7, 0, 0, 100);
            Assert.AreEqual("×7", VendorScreenFormat.OwnedTag(uncappedOwned));
            Assert.AreEqual("Owned 7", VendorScreenFormat.DetailOwnedLine(uncappedOwned));

            VendorItemView neg = VendorScreenFormat.BuildView(Ingredient("x", "X", -5), -2, -1, 0, 0);
            Assert.AreEqual("$0", VendorScreenFormat.PriceLine(neg));
            Assert.AreEqual("", VendorScreenFormat.CellTitle(default(VendorItemView)));
            Assert.AreEqual("$0", VendorScreenFormat.PriceLine(default(VendorItemView)));
        }

        [Test]
        public void TruncateWord_WordAwareAndHardClip()
        {
            Assert.AreEqual("", VendorScreenFormat.TruncateWord(null, 26));
            Assert.AreEqual("abc", VendorScreenFormat.TruncateWord("abc", 26));
            Assert.AreEqual("…", VendorScreenFormat.TruncateWord("abcdef", 1));
            Assert.AreEqual("", VendorScreenFormat.TruncateWord("abcdef", 0));
            string exact26 = "12345678901234567890123456";
            Assert.AreEqual(exact26, VendorScreenFormat.TruncateWord(exact26, 26), "exactly 26 untouched");
            // 27+ chars: word boundary cut keeps >= 8 chars
            Assert.AreEqual("Small-Batch Bourbon…", VendorScreenFormat.TruncateWord("Small-Batch Bourbon Reserve", 22));
            // trailing space at the boundary is trimmed
            string spaced = "Alpha Bravo Charlie Delta Echo Foxtrot";
            string cut = VendorScreenFormat.TruncateWord(spaced, 26);
            Assert.IsTrue(cut.Length <= 26, cut);
            Assert.IsTrue(cut.EndsWith("…", System.StringComparison.Ordinal), cut);
            Assert.AreEqual("Alpha Bravo Charlie Delta…", cut);
            // single long word: no boundary -> hard clip to max chars
            string hard = VendorScreenFormat.TruncateWord("Supercalifragilisticexpialidocious", 26);
            Assert.AreEqual(26, hard.Length, hard);
            Assert.AreEqual("Supercalifragilisticexpia…", hard);
            // only an early space (< 8 chars head) -> hard clip
            string early = VendorScreenFormat.TruncateWord("Big Supercalifragilisticexpialidocious", 26);
            Assert.AreEqual(26, early.Length, early);
            Assert.AreEqual("Big Supercalifragilistice…", early);

            VendorItemView longView = VendorScreenFormat.BuildView(Ingredient("tonic", "Extremely Long Imported Tonic Water", 12), 0, 20, 0, 100);
            string title = VendorScreenFormat.CellTitle(longView);
            Assert.AreEqual("Extremely Long Imported…", title);
            Assert.IsTrue(title.Length <= VendorScreenFormat.MaxCellTitleLength, title);
        }

        [Test]
        public void Inventory_EntriesLinesAndIconId()
        {
            InventoryEntry b = VendorScreenFormat.MakeInventoryEntry(" bourbon ", "Small-Batch Bourbon", 2, false);
            Assert.AreEqual("bourbon", b.id);
            Assert.AreEqual("bourbon", b.iconId, "bottle icon id = product id");
            Assert.AreEqual("Small-Batch Bourbon", b.name);
            Assert.AreEqual(2, b.count);
            Assert.IsFalse(b.isIngredient);

            InventoryEntry i = VendorScreenFormat.MakeInventoryEntry("hot_sauce", "", 3, true);
            Assert.AreEqual("hot_sauce", i.iconId, "ingredient icon id = ingredient id");
            Assert.AreEqual("hot_sauce", i.name, "missing name falls back to the id");
            Assert.IsTrue(i.isIngredient);
            Assert.AreEqual(0, VendorScreenFormat.MakeInventoryEntry("x", "X", -4, true).count, "negative count clamps to 0");
            Assert.AreEqual("Hot Sauce ×10", VendorScreenFormat.InventoryLine(VendorScreenFormat.MakeInventoryEntry("hot_sauce", "Hot Sauce", 10, true)));
            Assert.AreEqual("bourbon ×2", VendorScreenFormat.InventoryLine(VendorScreenFormat.MakeInventoryEntry("bourbon", "", 2, false)), "nameless line uses the id");
            Assert.AreEqual("Item ×0", VendorScreenFormat.InventoryLine(default(InventoryEntry)), "empty entry line");

            // Legacy entries have no quality/recipe: MakeInventoryEntry leaves tag/detail empty.
            Assert.AreEqual("", b.tag);
            Assert.AreEqual("", b.detail);
            Assert.AreEqual(0, b.qualityPercent);

            // One row per REAL carried stack: NormalizeInventory no longer merges same-id entries
            // (two bourbon entries are two carried stacks in Core when quality/recipe differ).
            List<InventoryEntry> raw = new List<InventoryEntry>
            {
                VendorScreenFormat.MakeInventoryEntry("bourbon", "Small-Batch Bourbon", 2, false),
                VendorScreenFormat.MakeInventoryEntry("hot_sauce", "Hot Sauce", 3, true),
                VendorScreenFormat.MakeInventoryEntry("bourbon", "Small-Batch Bourbon", 3, false),
                VendorScreenFormat.MakeInventoryEntry("rye", "Rye", 0, false)
            };
            List<InventoryEntry> rows = VendorScreenFormat.NormalizeInventory(raw);
            Assert.AreEqual(3, rows.Count, "every positive-count stack kept, zero-count dropped (no merging)");
            Assert.AreEqual("bourbon", rows[0].id, "first-seen order kept");
            Assert.AreEqual(2, rows[0].count, "first stack keeps its own count (not summed)");
            Assert.AreEqual(3, rows[1].count);
            Assert.AreEqual(3, rows[2].count, "second bourbon stack stays its own row");
            Assert.AreEqual(0, VendorScreenFormat.NormalizeInventory(null).Count, "null-safe");
            Assert.AreEqual("3 stacks · 8 items", VendorScreenFormat.InventoryCountLine(raw));
            Assert.AreEqual("1 stack · 5 items", VendorScreenFormat.InventoryCountLine(new List<InventoryEntry> { VendorScreenFormat.MakeInventoryEntry("bourbon", "Small-Batch Bourbon", 5, false) }));
            Assert.AreEqual("0 stacks · 0 items", VendorScreenFormat.InventoryCountLine(new List<InventoryEntry>()));

            // Real stacks: plain Q100 + mixed Q120 of the same product are two rows with quality/recipe.
            InventoryEntry mixed = VendorScreenFormat.MakeStackEntry("bourbon", "Small-Batch Bourbon", 2, false, 120, "Energy Drink ×1");
            Assert.AreEqual("Q120", mixed.tag, "bottle stack tag = Q<qualityPercent>");
            Assert.AreEqual(120, mixed.qualityPercent);
            Assert.AreEqual("Energy Drink ×1", mixed.detail);
            Assert.AreEqual("Small-Batch Bourbon · Q120 · Energy Drink ×1", VendorScreenFormat.InventoryRowText(mixed));
            Assert.AreEqual("Small-Batch Bourbon · Q120 · Energy Drink ×1 · ×2", VendorScreenFormat.InventoryLine(mixed));
            InventoryEntry plain = VendorScreenFormat.MakeStackEntry("bourbon", "Small-Batch Bourbon", 4, false, 100, "Plain");
            Assert.AreEqual("Q100", plain.tag);
            Assert.AreEqual("Small-Batch Bourbon · Q100 · Plain", VendorScreenFormat.InventoryRowText(plain));
            Assert.AreEqual("Small-Batch Bourbon · Q100 · Plain · ×4", VendorScreenFormat.InventoryLine(plain));
            InventoryEntry noDetail = VendorScreenFormat.MakeStackEntry("rye", "Rye", 1, false, 80, "");
            Assert.AreEqual("Rye · Q80 · Plain", VendorScreenFormat.InventoryRowText(noDetail), "empty recipe detail reads Plain");
            InventoryEntry ing = VendorScreenFormat.MakeStackEntry("energy_drink", "Energy Drink", 6, true, 0, "");
            Assert.AreEqual("", ing.tag, "ingredients carry no quality tag");
            Assert.AreEqual("Energy Drink", VendorScreenFormat.InventoryRowText(ing));
            Assert.AreEqual("Energy Drink ×6", VendorScreenFormat.InventoryLine(ing));
            List<InventoryEntry> stacks = new List<InventoryEntry> { mixed, plain, ing };
            Assert.AreEqual("3 stacks · 12 items", VendorScreenFormat.InventoryCountLine(stacks), "3 real stacks (2 bourbon stacks + 1 mix-in), 2 + 4 + 6 units");
            List<InventoryEntry> normalized = VendorScreenFormat.NormalizeInventory(stacks);
            Assert.AreEqual(3, normalized.Count, "the two bourbon stacks are NOT merged");
            Assert.AreEqual("Q120", normalized[0].tag);
            Assert.AreEqual("Q100", normalized[1].tag);
            Assert.AreEqual("Energy Drink ×6", VendorScreenFormat.InventoryLine(normalized[2]));
            Assert.AreEqual("Small-Batch Bourbon · Q120 · Energy Drink ×1 · ×2\nSmall-Batch Bourbon · Q100 · Plain · ×4\nEnergy Drink ×6", VendorScreenFormat.InventoryText(stacks, 8));
            // missing tag is derived from qualityPercent on normalize
            InventoryEntry untagged = VendorScreenFormat.MakeInventoryEntry("rye", "Rye", 1, false);
            untagged.qualityPercent = 120;
            Assert.AreEqual("Q120", VendorScreenFormat.NormalizeInventory(new List<InventoryEntry> { untagged })[0].tag);
        }

        [Test]
        public void SlotRoom_AndBottleCapacityLine()
        {
            // SlotRoom: free same-key stack space + free slots x perSlot, clamped by capRoom.
            Assert.AreEqual(0, VendorScreenFormat.SlotRoom(0, 20, 0, 160), "8/8 slots full, no same-key room");
            Assert.AreEqual(5, VendorScreenFormat.SlotRoom(0, 20, 5, 160), "full slots, 5 units fit in an existing stack");
            Assert.AreEqual(100, VendorScreenFormat.SlotRoom(5, 20, 0, 160), "5 free slots x 20");
            Assert.AreEqual(105, VendorScreenFormat.SlotRoom(5, 20, 5, 160), "5 free slots + 5 in existing");
            Assert.AreEqual(12, VendorScreenFormat.SlotRoom(5, 20, 5, 12), "clamped by BottleCapacity room");
            Assert.AreEqual(0, VendorScreenFormat.SlotRoom(-3, 20, -1, -4), "negative inputs clamp to 0");
            Assert.AreEqual(0, VendorScreenFormat.SlotRoom(5, 0, 5, 160), "perSlot 0 -> no room");
            Assert.AreEqual(3, VendorScreenFormat.SlotRoom(2, 1, 1, 500), "perSlot 1");

            Assert.AreEqual(VendorCapacity.Full, VendorScreenFormat.CapacityStatusForRoom(0, 1));
            Assert.AreEqual(VendorCapacity.Full, VendorScreenFormat.CapacityStatusForRoom(-2, 1));
            Assert.AreEqual(VendorCapacity.Tight, VendorScreenFormat.CapacityStatusForRoom(2, 5));
            Assert.AreEqual(VendorCapacity.Ok, VendorScreenFormat.CapacityStatusForRoom(5, 5));
            Assert.AreEqual(VendorCapacity.Ok, VendorScreenFormat.CapacityStatusForRoom(156, 10));

            Assert.AreEqual("Hotbar 2 / 8 slots — room for 120 more (6 free slots)", VendorScreenFormat.BottleCapacityLine(2, 8, 120, 6, 1));
            Assert.AreEqual("Hotbar 3 / 8 slots — room for 100 more (5 free slots)", VendorScreenFormat.BottleCapacityLine(3, 8, 100, 5, 5));
            Assert.AreEqual("Hotbar 8 / 8 slots — full", VendorScreenFormat.BottleCapacityLine(8, 8, 0, 0, 1), "all 8 slots full, nothing fits");
            Assert.AreEqual("Hotbar 8 / 8 slots — room for 2 in existing stacks", VendorScreenFormat.BottleCapacityLine(8, 8, 2, 0, 1), "full slots but same-key stack has space");
            Assert.AreEqual("Only room for 2 of 5 — Hotbar 8 / 8 slots", VendorScreenFormat.BottleCapacityLine(8, 8, 2, 0, 5), "tight: room < bulk keeps the slot count");
            Assert.AreEqual("Only room for 1 of 10 — Hotbar 7 / 8 slots", VendorScreenFormat.BottleCapacityLine(7, 8, 1, 1, 10), "tight with 1 free slot (perSlot 1)");
            Assert.IsTrue(VendorScreenFormat.BottleCapacityLine(8, 8, 2, 0, 1).Length <= 56, "bottle capacity line fits the 624 px line");
            Assert.IsTrue(VendorScreenFormat.BottleCapacityLine(3, 8, 100, 5, 5).Length <= 56, "bottle capacity line fits the 624 px line (free slots)");
            // ingredient path still uses the legacy CapacityLine wording
            Assert.AreEqual("Only room for 7 of 10", VendorScreenFormat.CapacityLine("Soda", 13, 20, 10));
        }

        [Test]
        public void BoughtLineWithWhere_OnlyWhenItFits48()
        {
            Assert.AreEqual("Bought 1 × Soda — $3. · added to Hotbar", VendorScreenFormat.BoughtLineWithWhere(1, "Soda", 3, VendorScreenFormat.WhereHotbar));
            Assert.AreEqual("Bought 1 × Energy Drink — $3. · added to Mix-ins", VendorScreenFormat.BoughtLineWithWhere(1, "Energy Drink", 3, VendorScreenFormat.WhereMixIns));
            Assert.AreEqual(48, VendorScreenFormat.BoughtLineWithWhere(1, "Energy Drink", 3, VendorScreenFormat.WhereMixIns).Length);
            // too long -> plain BoughtLine (the panel already shows the new row)
            Assert.AreEqual("Bought 1 × Small-Batch Bourbon — $10.", VendorScreenFormat.BoughtLineWithWhere(1, "Small-Batch Bourbon", 10, VendorScreenFormat.WhereHotbar));
            Assert.AreEqual("Bought 1 × Small-Batch Bourbon — $10.", VendorScreenFormat.BoughtLineWithWhere(1, "Small-Batch Bourbon", 10, ""));
            Assert.AreEqual("Bought 2 × Rye — $14.", VendorScreenFormat.BoughtLineWithWhere(2, "Rye", 14, null));
            Assert.IsTrue(VendorScreenFormat.BoughtLineWithWhere(1, "Energy Drink", 3, VendorScreenFormat.WhereMixIns).Length <= VendorScreenFormat.MaxFeedbackLength);
            Assert.IsTrue(VendorScreenFormat.BoughtLineWithWhere(10, "Extremely Long Imported Tonic Water Name", 1234567, VendorScreenFormat.WhereHotbar).Length <= VendorScreenFormat.MaxFeedbackLength);
        }

        [Test]
        public void Inventory_EmptyOverflowAndText()
        {
            List<InventoryEntry> empty = new List<InventoryEntry>();
            Assert.AreEqual("Empty — nothing bought yet.", VendorScreenFormat.InventoryText(empty, 8));
            Assert.AreEqual("Empty — nothing bought yet.", VendorScreenFormat.InventoryText(null, 8));
            Assert.AreEqual(0, VendorScreenFormat.InventoryHidden(empty, 8));

            List<InventoryEntry> one = new List<InventoryEntry> { VendorScreenFormat.MakeInventoryEntry("bourbon", "Small-Batch Bourbon", 5, false) };
            Assert.AreEqual("Small-Batch Bourbon ×5", VendorScreenFormat.InventoryText(one, 8));
            Assert.AreEqual(0, VendorScreenFormat.InventoryHidden(one, 8));

            List<InventoryEntry> ten = new List<InventoryEntry>();
            for (int n = 1; n <= 10; n++) ten.Add(VendorScreenFormat.MakeInventoryEntry("item_" + n, "Item " + n, n, n % 2 == 0));
            string text = VendorScreenFormat.InventoryText(ten, 8);
            string[] lines = text.Split('\n');
            Assert.AreEqual(8, lines.Length, "8 rows incl. the overflow row");
            Assert.AreEqual("Item 1 ×1", lines[0]);
            Assert.AreEqual("Item 7 ×7", lines[6]);
            Assert.AreEqual("+3 more", lines[7], "7 stacks shown + 3 hidden = 10");
            Assert.AreEqual(3, VendorScreenFormat.InventoryHidden(ten, 8));
            Assert.AreEqual("+10 more", VendorScreenFormat.InventoryText(ten, 1), "single row = overflow line only");
            Assert.AreEqual(10, VendorScreenFormat.InventoryHidden(ten, 1));
            string all = VendorScreenFormat.InventoryText(ten, 0);
            Assert.AreEqual(10, all.Split('\n').Length, "maxLines <= 0 = unlimited");
            Assert.AreEqual(0, VendorScreenFormat.InventoryHidden(ten, 0));
            Assert.IsFalse(all.Contains("more"));

            List<InventoryEntry> eight = new List<InventoryEntry>();
            for (int n = 1; n <= 8; n++) eight.Add(VendorScreenFormat.MakeInventoryEntry("item_" + n, "Item " + n, 1, false));
            string fit = VendorScreenFormat.InventoryText(eight, 8);
            Assert.AreEqual(8, fit.Split('\n').Length, "exactly 8 stacks fit with no overflow row");
            Assert.IsFalse(fit.Contains("more"));
            Assert.AreEqual("+3 more", VendorScreenFormat.InventoryMoreLine(3));
            Assert.AreEqual("+0 more", VendorScreenFormat.InventoryMoreLine(-2));
        }
    }
}
#endif
