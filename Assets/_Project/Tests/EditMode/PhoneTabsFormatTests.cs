#if UNITY_EDITOR
// UNITY_EDITOR guard (same as WarRoomFormatTests / SyndicateFormatTests / CharacterSelectFormatTests):
// PhoneTabsFormat lives in Scripts/UI/PhoneTabsFormat.cs (assembly UL.UI, namespace Underlord.UI).
// Tools/CoreVerifier compiles Tests/EditMode/** engine-free WITHOUT the gameplay/UI assemblies, so
// this file is compiled out there (a [Test] method body does not need usings to resolve at parse
// time; Unity's EditMode assembly references UL.UI, so the fixture runs in Unity's Test Runner).
using System.Collections.Generic;
using NUnit.Framework;
using Underlord.UI;

namespace Underlord.Core.Tests
{
    /// <summary>Pure text tests for PhoneTabsFormat (Wave B phone tab strip shell, hands-loop §2.2).</summary>
    [TestFixture]
    public class PhoneTabsFormatTests
    {
        [Test]
        public void Tabs_SevenTabsCopyAndIndexes()
        {
            Assert.AreEqual(8, PhoneTabsFormat.TabCount);
            Assert.AreEqual(0, PhoneTabsFormat.TabMessages);
            Assert.AreEqual(1, PhoneTabsFormat.TabProducts);
            Assert.AreEqual(2, PhoneTabsFormat.TabDeliveries);
            Assert.AreEqual(3, PhoneTabsFormat.TabMap);
            Assert.AreEqual(4, PhoneTabsFormat.TabDealers);
            Assert.AreEqual(5, PhoneTabsFormat.TabBank);
            Assert.AreEqual(6, PhoneTabsFormat.TabLedger);
            Assert.AreEqual(7, PhoneTabsFormat.TabBusinesses);
            Assert.AreEqual(8, PhoneTabsFormat.TabNames.Length);
            Assert.AreEqual("Messages", PhoneTabsFormat.TabNames[0]);
            Assert.AreEqual("Products", PhoneTabsFormat.TabNames[1]);
            Assert.AreEqual("Deliveries", PhoneTabsFormat.TabNames[2]);
            Assert.AreEqual("Map", PhoneTabsFormat.TabNames[3]);
            Assert.AreEqual("Dealers", PhoneTabsFormat.TabNames[4]);
            Assert.AreEqual("Bank", PhoneTabsFormat.TabNames[5]);
            Assert.AreEqual("Ledger", PhoneTabsFormat.TabNames[6]);
            Assert.AreEqual("Businesses", PhoneTabsFormat.TabNames[7]);
            Assert.AreEqual("Messages", PhoneTabsFormat.TabWord(0));
            Assert.AreEqual("Dealers", PhoneTabsFormat.TabWord(4));
            Assert.AreEqual("Bank", PhoneTabsFormat.TabWord(5));
            Assert.AreEqual("Ledger", PhoneTabsFormat.TabWord(6));
            Assert.AreEqual("Businesses", PhoneTabsFormat.TabWord(7));
            Assert.AreEqual("", PhoneTabsFormat.TabWord(-1));
            Assert.AreEqual("", PhoneTabsFormat.TabWord(8));
            Assert.AreEqual("> Messages", PhoneTabsFormat.TabLabel(0, true));
            Assert.AreEqual("Messages", PhoneTabsFormat.TabLabel(0, false));
            Assert.AreEqual("> Dealers", PhoneTabsFormat.TabLabel(4, true));
            Assert.AreEqual("> Bank", PhoneTabsFormat.TabLabel(5, true));
            Assert.AreEqual("Bank", PhoneTabsFormat.TabLabel(5, false));
            Assert.AreEqual("> Ledger", PhoneTabsFormat.TabLabel(6, true));
            Assert.AreEqual("Ledger", PhoneTabsFormat.TabLabel(6, false));
            Assert.AreEqual("> Businesses", PhoneTabsFormat.TabLabel(7, true));
            Assert.AreEqual("Products", PhoneTabsFormat.TabLabel(1, false));
            Assert.AreEqual("", PhoneTabsFormat.TabLabel(8, true));
        }

        [Test]
        public void Tabs_PageTitles()
        {
            Assert.AreEqual("MESSAGES", PhoneTabsFormat.PageTitle(0));
            Assert.AreEqual("PRODUCTS", PhoneTabsFormat.PageTitle(1));
            Assert.AreEqual("DELIVERIES", PhoneTabsFormat.PageTitle(2));
            Assert.AreEqual("MAP", PhoneTabsFormat.PageTitle(3));
            Assert.AreEqual("DEALERS", PhoneTabsFormat.PageTitle(4));
            Assert.AreEqual("BANK", PhoneTabsFormat.PageTitle(5));
            Assert.AreEqual("LEDGER", PhoneTabsFormat.PageTitle(6));
            Assert.AreEqual("", PhoneTabsFormat.PageTitle(9));
        }

        [Test]
        public void Tabs_PrefabNodeNames()
        {
            Assert.AreEqual(8, PhoneTabsFormat.PageNodeNames.Length);
            Assert.AreEqual("PHONE_Feed", PhoneTabsFormat.PageNodeName(0));
            Assert.AreEqual("PHONE_Page_Products", PhoneTabsFormat.PageNodeName(1));
            Assert.AreEqual("PHONE_Page_Deliveries", PhoneTabsFormat.PageNodeName(2));
            Assert.AreEqual("PHONE_Page_Map", PhoneTabsFormat.PageNodeName(3));
            Assert.AreEqual("PHONE_Page_Dealers", PhoneTabsFormat.PageNodeName(4));
            Assert.AreEqual("PHONE_Page_Bank", PhoneTabsFormat.PageNodeName(5));
            Assert.AreEqual("PHONE_Page_Ledger", PhoneTabsFormat.PageNodeName(6));
            Assert.AreEqual("PHONE_Page_Businesses", PhoneTabsFormat.PageNodeName(7));
            Assert.AreEqual("", PhoneTabsFormat.PageNodeName(-1));
            Assert.AreEqual("PHONE_Tab_1", PhoneTabsFormat.TabNodeName(0));
            Assert.AreEqual("PHONE_Tab_5", PhoneTabsFormat.TabNodeName(4));
            Assert.AreEqual("PHONE_Tab_6", PhoneTabsFormat.TabNodeName(5));
            Assert.AreEqual("PHONE_Tab_7", PhoneTabsFormat.TabNodeName(6));
            Assert.AreEqual("PHONE_Tab_8", PhoneTabsFormat.TabNodeName(7));
            Assert.AreEqual("PHONE_Tab_6_Label", PhoneTabsFormat.TabLabelNodeName(5));
            Assert.AreEqual("PHONE_Tab_7_Label", PhoneTabsFormat.TabLabelNodeName(6));
            Assert.AreEqual("PHONE_Tab_3_Label", PhoneTabsFormat.TabLabelNodeName(2));
            Assert.AreEqual("", PhoneTabsFormat.TabNodeName(8));
            Assert.AreEqual("", PhoneTabsFormat.TabLabelNodeName(-1));
        }

        [Test]
        public void Tabs_NextTabWraps()
        {
            Assert.AreEqual(1, PhoneTabsFormat.NextTab(0, 1));
            Assert.AreEqual(4, PhoneTabsFormat.NextTab(3, 1));
            Assert.AreEqual(5, PhoneTabsFormat.NextTab(4, 1));
            Assert.AreEqual(6, PhoneTabsFormat.NextTab(5, 1));
            Assert.AreEqual(7, PhoneTabsFormat.NextTab(6, 1));
            Assert.AreEqual(0, PhoneTabsFormat.NextTab(7, 1));
            Assert.AreEqual(7, PhoneTabsFormat.NextTab(0, -1));
            Assert.AreEqual(0, PhoneTabsFormat.NextTab(1, -1));
            Assert.AreEqual(2, PhoneTabsFormat.NextTab(0, 2));
            Assert.AreEqual(6, PhoneTabsFormat.NextTab(0, -2));
            Assert.AreEqual(2, PhoneTabsFormat.NextTab(2, 0));
            Assert.AreEqual(0, PhoneTabsFormat.NextTab(99, 0));
            Assert.AreEqual(1, PhoneTabsFormat.NextTab(-8, 1));
            Assert.AreEqual(1, PhoneTabsFormat.NextTab(0, 9));
            Assert.AreEqual(4, PhoneTabsFormat.NextTab(0, 12));
            Assert.AreEqual(4, PhoneTabsFormat.NextTab(4, 8));
        }

        [Test]
        public void Hints_NavAndPerTab()
        {
            Assert.AreEqual("[A/D] tab · [Tab] close", PhoneTabsFormat.NavHint);
            Assert.AreEqual("[A/D] tab · [C] Crew · [Tab] close", PhoneTabsFormat.NavHintWithCrew);
            Assert.AreEqual("[Enter] Open map", PhoneTabsFormat.MapActionHint);
            Assert.AreEqual("Open map", PhoneTabsFormat.MapOpenLabel);
            Assert.AreEqual("Messages · [A/D] tab · [Tab] close", PhoneTabsFormat.TabHint(0));
            Assert.AreEqual("Products · [A/D] tab · [Tab] close", PhoneTabsFormat.TabHint(1));
            Assert.AreEqual("Deliveries · [A/D] tab · [W/S] row · [Enter] confirm · [Tab] close", PhoneTabsFormat.TabHint(2));
            Assert.AreEqual("Map · [A/D] tab · [Enter] Open map · [Tab] close", PhoneTabsFormat.TabHint(3));
            Assert.AreEqual("Dealers · [A/D] tab · [Tab] close", PhoneTabsFormat.TabHint(4));
            Assert.AreEqual("Bank · [A/D] tab · [W/S] row · [Enter] confirm · [Tab] close", PhoneTabsFormat.TabHint(5));
            Assert.AreEqual("Ledger · [A/D] tab · [Tab] close", PhoneTabsFormat.TabHint(6));
            Assert.AreEqual("[W/S] row · [Enter] confirm", PhoneTabsFormat.BankActionHint);
            Assert.AreEqual("[W/S] row · [Enter] confirm", PhoneTabsFormat.DeliveriesActionHint);
            // Every per-tab hint stays inside the 360x40 PHONE_Tab_Hint box (2 wrapped lines at 17px, ~80 chars).
            for (int t = 0; t < PhoneTabsFormat.TabCount; t++)
            {
                Assert.LessOrEqual(PhoneTabsFormat.TabHint(t).Length, 80, "tab hint fits two lines: tab " + t);
                Assert.LessOrEqual(PhoneTabsFormat.TabHint(t, true).Length, 80, "tab hint with crew fits two lines: tab " + t);
                Assert.IsTrue(PhoneTabsFormat.TabHint(t).EndsWith("[Tab] close"), "tab hint ends with [Tab] close: tab " + t);
            }
            Assert.IsTrue(PhoneTabsFormat.TabHint(PhoneTabsFormat.TabDeliveries).Contains(PhoneTabsFormat.DeliveriesActionHint), "Deliveries tab hint lists its row keys");
            Assert.AreEqual("Messages · [A/D] tab · [Tab] close", PhoneTabsFormat.TabHint(99));
        }

        [Test]
        public void Hints_WithCrewInsert()
        {
            Assert.AreEqual("Products · [A/D] tab · [C] Crew · [Tab] close", PhoneTabsFormat.TabHint(1, true));
            Assert.AreEqual("Deliveries · [A/D] tab · [W/S] row · [Enter] confirm · [C] Crew · [Tab] close", PhoneTabsFormat.TabHint(2, true));
            Assert.AreEqual("Map · [A/D] tab · [Enter] Open map · [C] Crew · [Tab] close", PhoneTabsFormat.TabHint(3, true));
            Assert.AreEqual("Messages · [A/D] tab · [C] Crew · [Tab] close", PhoneTabsFormat.TabHint(0, true));
            Assert.AreEqual("Bank · [A/D] tab · [W/S] row · [Enter] confirm · [C] Crew · [Tab] close", PhoneTabsFormat.TabHint(5, true));
        }

        [Test]
        public void Placeholders_ExactCopy()
        {
            Assert.AreEqual("No deals yet — offers arrive daily.", PhoneTabsFormat.NoDealsLine);
            Assert.AreEqual("No deliveries — the phone stays quiet.", PhoneTabsFormat.NoDeliveriesLine);
            Assert.AreEqual("Deal map — open the map screen.", PhoneTabsFormat.DealMapLine);
            Assert.AreEqual("No dealers on the street yet.", PhoneTabsFormat.NoDealersLine);
            Assert.AreEqual(PhoneTabsFormat.NoDealsLine, PhoneTabsFormat.ProductsEmptyLine);
            Assert.AreEqual(PhoneTabsFormat.NoDeliveriesLine, PhoneTabsFormat.DeliveriesEmptyLine);
            Assert.AreEqual(PhoneTabsFormat.NoDealersLine, PhoneTabsFormat.DealersEmptyLine);
            Assert.AreEqual(PhoneTabsFormat.DealMapLine, PhoneTabsFormat.MapText());
        }

        [Test]
        public void Products_MoneyAndLine()
        {
            Assert.AreEqual("$24", PhoneTabsFormat.Money(24));
            Assert.AreEqual("$1,200", PhoneTabsFormat.Money(1200));
            Assert.AreEqual("$0", PhoneTabsFormat.Money(0));
            Assert.AreEqual("Heartland Green · $24 · stack 0", PhoneTabsFormat.ProductLine("Heartland Green", 24, 0));
            Assert.AreEqual("Sealed Packs · $20 · stack 6", PhoneTabsFormat.ProductLine("Sealed Packs", 20, 6));
            Assert.AreEqual("Hot Parts · $46 · stack 0", PhoneTabsFormat.ProductLine("  Hot Parts  ", 46, -3));
            Assert.AreEqual("", PhoneTabsFormat.ProductLine("", 24, 1));
            Assert.AreEqual("", PhoneTabsFormat.ProductLine(null, 24, 1));
        }

        [Test]
        public void Products_HeaderAndText()
        {
            Assert.AreEqual("Products · 4 in hand", PhoneTabsFormat.ProductsHeader(4));
            Assert.AreEqual("Products · 0 in hand", PhoneTabsFormat.ProductsHeader(-2));
            List<string> lines = new List<string>();
            lines.Add("Heartland Green · $24 · stack 3");
            lines.Add("Sealed Packs · $20 · stack 1");
            Assert.AreEqual("Products · 4 in hand\nHeartland Green · $24 · stack 3\nSealed Packs · $20 · stack 1", PhoneTabsFormat.ProductsText(lines, 4));
            Assert.AreEqual(PhoneTabsFormat.ProductsEmptyLine, PhoneTabsFormat.ProductsText(null, 0));
            Assert.AreEqual(PhoneTabsFormat.ProductsEmptyLine, PhoneTabsFormat.ProductsText(new List<string>(), 0));
            Assert.AreEqual(PhoneTabsFormat.ProductsEmptyLine, PhoneTabsFormat.ProductsText(new List<string> { "", "  " }, 0));
            Assert.AreEqual("Products · 1 in hand\nA · $1 · stack 1", PhoneTabsFormat.ProductsText(new List<string> { "A · $1 · stack 1", "" }, 1));
        }

        [Test]
        public void Deliveries_HeaderAndPlaceholder()
        {
            Assert.AreEqual("Deliveries · 2 open", PhoneTabsFormat.DeliveriesHeader(2));
            Assert.AreEqual("Deliveries · 0 open", PhoneTabsFormat.DeliveriesHeader(-1));
            Assert.AreEqual("No deliveries — the phone stays quiet.", PhoneTabsFormat.DeliveriesText(0, null));
            Assert.AreEqual("No deliveries — the phone stays quiet.", PhoneTabsFormat.DeliveriesText(2, null));
            Assert.AreEqual("No deliveries — the phone stays quiet.", PhoneTabsFormat.DeliveriesText(2, new List<string>()));
            Assert.AreEqual("No deliveries — the phone stays quiet.", PhoneTabsFormat.DeliveriesText(-3, new List<string> { "x" }));
        }

        [Test]
        public void Deliveries_OpenRows()
        {
            List<string> rows = new List<string> { "Delivery: Sealed Packs ×6 → Downtown · $28/unit · 4h left", "Delivery: Hot Parts ×2 → The Docks · $52/unit · 2h left" };
            Assert.AreEqual("Deliveries · 2 open\nDelivery: Sealed Packs ×6 → Downtown · $28/unit · 4h left\nDelivery: Hot Parts ×2 → The Docks · $52/unit · 2h left",
                PhoneTabsFormat.DeliveriesText(2, rows));
        }

        [Test]
        public void Dealers_HeaderAndLine()
        {
            Assert.AreEqual("Dealers · 1 on the street", PhoneTabsFormat.DealersHeader(1));
            Assert.AreEqual("Dealers · 0 on the street", PhoneTabsFormat.DealersHeader(-1));
            Assert.AreEqual("Rosa · Botanist", PhoneTabsFormat.DealerLine("Rosa", "Botanist"));
            Assert.AreEqual("Vince Marlow · Handler", PhoneTabsFormat.DealerLine("  Vince Marlow ", " Handler "));
            Assert.AreEqual("Rosa", PhoneTabsFormat.DealerLine("Rosa", ""));
            Assert.AreEqual("Rosa", PhoneTabsFormat.DealerLine("Rosa", null));
            Assert.AreEqual("", PhoneTabsFormat.DealerLine("", "Botanist"));
            Assert.AreEqual("", PhoneTabsFormat.DealerLine(null, "Botanist"));
        }

        [Test]
        public void Dealers_TextRowsAndPlaceholder()
        {
            Assert.AreEqual("No dealers on the street yet.", PhoneTabsFormat.DealersText(null));
            Assert.AreEqual("No dealers on the street yet.", PhoneTabsFormat.DealersText(new List<string>()));
            Assert.AreEqual("No dealers on the street yet.", PhoneTabsFormat.DealersText(new List<string> { "", "  " }));
            Assert.AreEqual("Dealers · 1 on the street\nRosa · Botanist", PhoneTabsFormat.DealersText(new List<string> { "Rosa · Botanist" }));
            Assert.AreEqual("Dealers · 2 on the street\nRosa · Botanist\nVince Marlow · Handler",
                PhoneTabsFormat.DealersText(new List<string> { "Rosa · Botanist", "Vince Marlow · Handler" }));
        }

        [Test]
        public void Map_TextAndActionCopy()
        {
            Assert.AreEqual("Deal map — open the map screen.", PhoneTabsFormat.MapText());
            Assert.AreEqual(PhoneTabsFormat.MapText(), PhoneTabsFormat.DealMapLine);
            Assert.IsTrue(PhoneTabsFormat.TabHint(3).IndexOf("[Enter] Open map", System.StringComparison.Ordinal) >= 0);
            Assert.IsTrue(PhoneTabsFormat.TabHint(0).IndexOf("[Enter] Open map", System.StringComparison.Ordinal) < 0);
        }

        [Test]
        public void Deals_OfferLinesAndHours()
        {
            Assert.AreEqual("Offer: 3 Heartland Green → Red Mesa · $27 each · expires in 4h", PhoneTabsFormat.OfferLine(3, "Heartland Green", "Red Mesa", "", 27, 4));
            Assert.AreEqual("Offer: 1 Sealed Packs → Ashford · Downtown · $20 each · expires in 12h", PhoneTabsFormat.OfferLine(1, "Sealed Packs", "Ashford", "Downtown", 20, 12));
            Assert.AreEqual("> Offer: 3 Heartland Green → Red Mesa · $27 each · expires in 4h", PhoneTabsFormat.OfferLine(3, "Heartland Green", "Red Mesa", null, 27, 4, true));
            Assert.AreEqual("Offer: 3 Heartland Green → Red Mesa · $27 each · expired", PhoneTabsFormat.OfferLine(3, "Heartland Green", "Red Mesa", "", 27, 0));
            Assert.AreEqual("Offer: 1 Heartland Green → Red Mesa · $27 each · expired", PhoneTabsFormat.OfferLine(0, "Heartland Green", "Red Mesa", "", 27, -2));
            Assert.AreEqual("", PhoneTabsFormat.OfferLine(3, "", "Red Mesa", "", 27, 4));
            Assert.AreEqual("4h", PhoneTabsFormat.HoursText(4));
            Assert.AreEqual("0h", PhoneTabsFormat.HoursText(-3));
            Assert.AreEqual("Red Mesa", PhoneTabsFormat.Destination("Red Mesa", ""));
            Assert.AreEqual("Red Mesa · The Strip", PhoneTabsFormat.Destination("Red Mesa", "The Strip"));
            Assert.AreEqual("The Strip", PhoneTabsFormat.Destination("", "The Strip"));
            Assert.AreEqual("Offers (2)", PhoneTabsFormat.OffersHeader(2));
            Assert.AreEqual("Deals (1)", PhoneTabsFormat.DealsHeader(1));
            Assert.AreEqual("Offers (0)", PhoneTabsFormat.OffersHeader(-1));
        }

        [Test]
        public void Deals_PendingRowsLateAndCourtesy()
        {
            Assert.AreEqual("Take 3 Heartland Green to Red Mesa — 2h left · on time +1 courtesy", PhoneTabsFormat.PendingDealLine(3, "Heartland Green", "Red Mesa", "", 2, 1));
            Assert.AreEqual("> Take 3 Heartland Green to Red Mesa — 2h left · on time +1 courtesy", PhoneTabsFormat.PendingDealLine(3, "Heartland Green", "Red Mesa", "", 2, 1, true));
            Assert.AreEqual("Take 2 Sealed Packs to Ashford — LATE", PhoneTabsFormat.PendingDealLine(2, "Sealed Packs", "Ashford", "", -1, 1));
            Assert.AreEqual("Take 2 Sealed Packs to Ashford — 0h left · on time +1 courtesy", PhoneTabsFormat.PendingDealLine(2, "Sealed Packs", "Ashford", "", 0, 1));
            Assert.AreEqual("Take 2 Sealed Packs to Ashford — 3h left", PhoneTabsFormat.PendingDealLine(2, "Sealed Packs", "Ashford", "", 3, 0));
            Assert.AreEqual("", PhoneTabsFormat.PendingDealLine(2, "", "Ashford", "", 3, 1));
        }

        [Test]
        public void Deals_LastLineAndActions()
        {
            Assert.AreEqual("Last: sold 3 Heartland Green — $81 + $8 curfew + 1 courtesy", PhoneTabsFormat.LastDealLine(3, "Heartland Green", 81, 8, 1));
            Assert.AreEqual("Last: sold 3 Heartland Green — $81 + 1 courtesy", PhoneTabsFormat.LastDealLine(3, "Heartland Green", 81, 0, 1));
            Assert.AreEqual("Last: sold 3 Heartland Green — $89", PhoneTabsFormat.LastDealLine(3, "Heartland Green", 89, 0, 0));
            Assert.AreEqual("Last: sold 0 Heartland Green — $0", PhoneTabsFormat.LastDealLine(-2, "Heartland Green", -5, 0, 0));
            Assert.AreEqual("", PhoneTabsFormat.LastDealLine(3, "", 81, 8, 1));
            Assert.AreEqual("[Enter] Accept offer · [D] Decline", PhoneTabsFormat.DealActionsLine(true, false));
            Assert.AreEqual("[Enter] Complete deal", PhoneTabsFormat.DealActionsLine(false, true));
            Assert.AreEqual("", PhoneTabsFormat.DealActionsLine(false, false));
            Assert.AreEqual("[Enter] Accept offer", PhoneTabsFormat.AcceptOfferAction);
            Assert.AreEqual("[Enter] Complete deal", PhoneTabsFormat.CompleteDealAction);
            Assert.AreEqual("[D] Decline", PhoneTabsFormat.DeclineOfferAction);
            Assert.AreEqual("No open deals — accept an offer to take one on.", PhoneTabsFormat.NoOpenDealsLine);
        }

        [Test]
        public void Deals_DeliveriesTextComposition()
        {
            Assert.AreEqual("No deliveries — the phone stays quiet.", PhoneTabsFormat.DeliveriesText(null, null));
            Assert.AreEqual("No deliveries — the phone stays quiet.", PhoneTabsFormat.DeliveriesText(new List<string>(), new List<string>(), "", "", ""));
            string offersOnly = PhoneTabsFormat.DeliveriesText(new List<string> { "Offer: 3 Heartland Green → Red Mesa · $27 each · expires in 4h" }, null, "", "", "[Enter] Accept offer · [D] Decline");
            Assert.AreEqual("Offers (1)\nOffer: 3 Heartland Green → Red Mesa · $27 each · expires in 4h\nDeals (0)\nNo open deals — accept an offer to take one on.\n[Enter] Accept offer · [D] Decline", offersOnly);
            string dealsOnly = PhoneTabsFormat.DeliveriesText(null, new List<string> { "Take 3 Heartland Green to Red Mesa — 2h left · on time +1 courtesy" }, null, null, "[Enter] Complete deal");
            Assert.AreEqual("Offers (0)\nNo deals yet — offers arrive daily.\nDeals (1)\nTake 3 Heartland Green to Red Mesa — 2h left · on time +1 courtesy\n[Enter] Complete deal", dealsOnly);
            string full = PhoneTabsFormat.DeliveriesText(new List<string> { "Offer: 1 Sealed Packs → Ashford · $20 each · expires in 3h" }, new List<string> { "Take 2 Sealed Packs to Ashford — 1h left · on time +1 courtesy" }, "Last: sold 3 Heartland Green — $81 + $8 curfew + 1 courtesy", "Not enough 'packs' carried: need 2, have 0.", "");
            Assert.AreEqual("Offers (1)\nOffer: 1 Sealed Packs → Ashford · $20 each · expires in 3h\nDeals (1)\nTake 2 Sealed Packs to Ashford — 1h left · on time +1 courtesy\nLast: sold 3 Heartland Green — $81 + $8 curfew + 1 courtesy\nNot enough 'packs' carried: need 2, have 0.", full);
            string withErrorOnly = PhoneTabsFormat.DeliveriesText(null, null, null, "Deal offer expired: 'offer_3'.", null);
            Assert.IsTrue(withErrorOnly.StartsWith("Offers (0)\nNo deals yet — offers arrive daily.\nDeals (0)\nNo open deals — accept an offer to take one on.\nDeal offer expired: 'offer_3'.", System.StringComparison.Ordinal));
        }

        [Test]
        public void Dealers_RegularsAndStaffRows()
        {
            Assert.AreEqual("Regular: Della Mae · Red Mesa · hooked on House Pods (72)", PhoneTabsFormat.RegularLine("Della Mae", "Red Mesa", "House Pods", 72));
            Assert.AreEqual("Regular: Della Mae · Red Mesa · hooked on House Pods (72) · demanding", PhoneTabsFormat.RegularLine("Della Mae", "Red Mesa", "House Pods", 72, true));
            Assert.AreEqual("Regular: Bo · Ashford · hooked on Sealed Packs (0)", PhoneTabsFormat.RegularLine("Bo", "Ashford", "Sealed Packs", -5));
            Assert.AreEqual("Regular: Bo · Ashford · hooked on Sealed Packs (100)", PhoneTabsFormat.RegularLine("Bo", "Ashford", "Sealed Packs", 140));
            Assert.AreEqual("", PhoneTabsFormat.RegularLine("", "Ashford", "Sealed Packs", 5));
            Assert.AreEqual("Regulars · 1", PhoneTabsFormat.RegularsHeader(1));
            Assert.AreEqual("Regulars · 1\nRegular: Della Mae · Red Mesa · hooked on House Pods (72)", PhoneTabsFormat.RegularsText(new List<string> { "Regular: Della Mae · Red Mesa · hooked on House Pods (72)" }));
            Assert.AreEqual("", PhoneTabsFormat.RegularsText(null));
            Assert.AreEqual("", PhoneTabsFormat.RegularsText(new List<string>()));
            Assert.AreEqual("Botanist", PhoneTabsFormat.StaffRoleWord("botanist"));
            Assert.AreEqual("Handler", PhoneTabsFormat.StaffRoleWord("handler"));
            Assert.AreEqual("Dealer", PhoneTabsFormat.StaffRoleWord("dealer"));
            Assert.AreEqual("", PhoneTabsFormat.StaffRoleWord("bogus"));
            Assert.AreEqual("Active", PhoneTabsFormat.StaffStatusWord(true, 0, 100));
            Assert.AreEqual("Active", PhoneTabsFormat.StaffStatusWord(true, 100, 100));
            Assert.AreEqual("Under arrest", PhoneTabsFormat.StaffStatusWord(true, 101, 100));
            Assert.AreEqual("Quit", PhoneTabsFormat.StaffStatusWord(false, 500, 100));
            Assert.AreEqual("Rosa · Botanist · Ashford · $30/day · Active", PhoneTabsFormat.StaffLine("Rosa", "Botanist", "Ashford", 30, "Active"));
            Assert.AreEqual("Botanist 1 · Botanist · Millport · $30/day · Under arrest", PhoneTabsFormat.StaffLine("Botanist 1", "Botanist", "Millport", 30, "Under arrest"));
            Assert.AreEqual("Dealer 1 · $0/day", PhoneTabsFormat.StaffLine("Dealer 1", "", "", -4, ""));
            Assert.AreEqual("", PhoneTabsFormat.StaffLine("", "Botanist", "Ashford", 30, "Active"));
            Assert.AreEqual("Staff · 1 hired", PhoneTabsFormat.StaffHeader(1));
            Assert.AreEqual("", PhoneTabsFormat.StaffText(null));
            Assert.AreEqual("Staff · 2 hired\nRosa · Botanist · Ashford · $30/day · Active\nDealer 1 · Dealer · Red Mesa · $40/day · Active", PhoneTabsFormat.StaffText(new List<string> { "Rosa · Botanist · Ashford · $30/day · Active", "Dealer 1 · Dealer · Red Mesa · $40/day · Active" }));
        }

        [Test]
        public void Products_MarketTagOverload()
        {
            Assert.AreEqual("— steady", PhoneTabsFormat.MarketTag(1f));
            Assert.AreEqual("— steady", PhoneTabsFormat.MarketTag(1.004f));
            Assert.AreEqual("— steady", PhoneTabsFormat.MarketTag(float.NaN));
            Assert.AreEqual("▲ +12%", PhoneTabsFormat.MarketTag(1.12f));
            Assert.AreEqual("▲ +15%", PhoneTabsFormat.MarketTag(1.15f));
            Assert.AreEqual("▼ -20%", PhoneTabsFormat.MarketTag(0.80f));
            Assert.AreEqual("▼ -5%", PhoneTabsFormat.MarketTag(0.95f));
            Assert.AreEqual("Heartland Green · $24 · stack 0 · — steady", PhoneTabsFormat.ProductLine("Heartland Green", 24, 0, 1f));
            Assert.AreEqual("Heartland Green · $24 · stack 3 · ▲ +12%", PhoneTabsFormat.ProductLine("Heartland Green", 24, 3, 1.12f));
            Assert.AreEqual("Sealed Packs · $20 · stack 0 · ▼ -20%", PhoneTabsFormat.ProductLine("Sealed Packs", 20, 0, 0.8f));
            Assert.AreEqual("", PhoneTabsFormat.ProductLine("", 24, 0, 1.12f));
        }

        [Test]
        public void Bank_RowsAndSelection()
        {
            Assert.AreEqual(4, PhoneTabsFormat.BankRowCount);
            Assert.AreEqual(0, PhoneTabsFormat.BankRowDeposit);
            Assert.AreEqual(1, PhoneTabsFormat.BankRowWithdraw);
            Assert.AreEqual(2, PhoneTabsFormat.BankRowDepositAll);
            Assert.AreEqual(3, PhoneTabsFormat.BankRowWithdrawAll);
            Assert.AreEqual(100, PhoneTabsFormat.BankQuickAmount);
            Assert.AreEqual("Deposit $100", PhoneTabsFormat.BankRowLabel(0));
            Assert.AreEqual("Withdraw $100", PhoneTabsFormat.BankRowLabel(1));
            Assert.AreEqual("Deposit all", PhoneTabsFormat.BankRowLabel(2));
            Assert.AreEqual("Withdraw all", PhoneTabsFormat.BankRowLabel(3));
            Assert.AreEqual("", PhoneTabsFormat.BankRowLabel(-1));
            Assert.AreEqual("", PhoneTabsFormat.BankRowLabel(4));
            Assert.AreEqual("> Deposit $100", PhoneTabsFormat.BankRowLine(0, true));
            Assert.AreEqual("Deposit $100", PhoneTabsFormat.BankRowLine(0, false));
            Assert.AreEqual("> Withdraw all", PhoneTabsFormat.BankRowLine(3, true));
            Assert.AreEqual("", PhoneTabsFormat.BankRowLine(9, true));
            Assert.AreEqual("Deposit $100\n> Withdraw $100\nDeposit all\nWithdraw all", PhoneTabsFormat.BankRowsText(1));
        }

        [Test]
        public void Bank_BalanceInterestAndCleanLines()
        {
            Assert.AreEqual("Bank balance: $0", PhoneTabsFormat.BankBalanceLine(0));
            Assert.AreEqual("Bank balance: $1,240", PhoneTabsFormat.BankBalanceLine(1240));
            Assert.AreEqual("Bank balance: $0", PhoneTabsFormat.BankBalanceLine(-50));
            Assert.AreEqual("Interest: +$6/day (cap $250)", PhoneTabsFormat.BankInterestLine(6, 250));
            Assert.AreEqual("Interest: +$1,200/day (cap $250)", PhoneTabsFormat.BankInterestLine(1200, 250));
            Assert.AreEqual("Interest: +$3/day", PhoneTabsFormat.BankInterestLine(3, 0));
            Assert.AreEqual("Interest starts at $100", PhoneTabsFormat.BankInterestLine(0, 250));
            Assert.AreEqual("Interest starts at $50", PhoneTabsFormat.BankInterestLine(0, 250, 50));
            Assert.AreEqual("Interest starts at $0", PhoneTabsFormat.BankInterestLine(0, 250, -3));
            Assert.AreEqual("Clean cash: $310", PhoneTabsFormat.BankCleanLine(310));
            Assert.AreEqual("Clean cash: $0", PhoneTabsFormat.BankCleanLine(-9));
            Assert.AreEqual(100, PhoneTabsFormat.BankInterestStartsAt);
        }

        [Test]
        public void Bank_FeedbackAndErrorCopy()
        {
            Assert.AreEqual("Deposited $100", PhoneTabsFormat.BankDepositedLine(100));
            Assert.AreEqual("Deposited $1,240", PhoneTabsFormat.BankDepositedLine(1240));
            Assert.AreEqual("Deposited $0", PhoneTabsFormat.BankDepositedLine(-4));
            Assert.AreEqual("Withdrew $100", PhoneTabsFormat.BankWithdrewLine(100));
            Assert.AreEqual("Withdrew $310", PhoneTabsFormat.BankWithdrewLine(310));
            Assert.AreEqual("Not enough clean cash.", PhoneTabsFormat.NotEnoughCleanLine);
            Assert.AreEqual("Not enough in the bank.", PhoneTabsFormat.NotEnoughBankLine);
            Assert.AreEqual("The bank is not open yet.", PhoneTabsFormat.BankUnavailableLine);
        }

        [Test]
        public void Bank_TextComposition()
        {
            string body = PhoneTabsFormat.BankText(1240, 6, 250, 310, 0);
            Assert.AreEqual("Bank balance: $1,240\nInterest: +$6/day (cap $250)\nClean cash: $310\n> Deposit $100\nWithdraw $100\nDeposit all\nWithdraw all", body);
            string withFeedback = PhoneTabsFormat.BankText(1240, 6, 250, 310, 1, "Withdrew $100");
            Assert.AreEqual("Bank balance: $1,240\nInterest: +$6/day (cap $250)\nClean cash: $310\nDeposit $100\n> Withdraw $100\nDeposit all\nWithdraw all\nWithdrew $100", withFeedback);
            string error = PhoneTabsFormat.BankText(40, 0, 250, 310, 0, "Not enough in the bank.", "[Enter] Confirm");
            Assert.AreEqual("Bank balance: $40\nInterest starts at $100\nClean cash: $310\n> Deposit $100\nWithdraw $100\nDeposit all\nWithdraw all\nNot enough in the bank.\n[Enter] Confirm", error);
            string zero = PhoneTabsFormat.BankText(0, 0, 0, 0, 2);
            Assert.AreEqual("Bank balance: $0\nInterest starts at $100\nClean cash: $0\nDeposit $100\nWithdraw $100\n> Deposit all\nWithdraw all", zero);
        }

        [Test]
        public void Bank_SelectedRowMovesMarker()
        {
            string r3 = PhoneTabsFormat.BankText(500, 2, 250, 700, 3);
            Assert.IsTrue(r3.Contains("\nDeposit all\n> Withdraw all"));
            Assert.IsFalse(r3.Contains("> Deposit $100"));
        }

        [Test]
        public void Ledger_CashAndTributeLines()
        {
            Assert.AreEqual("The ledger is not open yet.", PhoneTabsFormat.LedgerUnavailableLine);
            Assert.AreEqual("Clean $1,240 · Dirty $340 · Bank $2,000", PhoneTabsFormat.LedgerCashLine(1240, 340, 2000));
            Assert.AreEqual("Clean $0 · Dirty $0 · Bank $0", PhoneTabsFormat.LedgerCashLine(-5, -1, -9));
            Assert.AreEqual("Tribute paid this week", PhoneTabsFormat.LedgerTributeLine(true, false, 1000, 0, 0));
            Assert.AreEqual("Tribute paid this week", PhoneTabsFormat.LedgerTributeLine(true, true, 1000, 7, 3));
            Assert.AreEqual("Tribute due Day 7 — $1,000 clean (3 days left)", PhoneTabsFormat.LedgerTributeLine(false, true, 1000, 7, 3));
            Assert.AreEqual("Tribute due Day 7 — $1,000 clean (1 day left)", PhoneTabsFormat.LedgerTributeLine(false, true, 1000, 7, 1));
            Assert.AreEqual("Tribute due Day 7 — $1,000 clean (today)", PhoneTabsFormat.LedgerTributeLine(false, true, 1000, 7, 0));
            Assert.AreEqual("Tribute due Day 14 — $1,500 clean (5 days left)", PhoneTabsFormat.LedgerTributeLine(false, true, 1500, 14, 5));
            Assert.AreEqual("", PhoneTabsFormat.LedgerTributeLine(false, false, 0, 0, 0));
            Assert.AreEqual("", PhoneTabsFormat.LedgerTributeLine(false, true, 0, 0, 0));
            // current-city trait row (CityTraitRules.LineFor feeds traitLine)
            Assert.AreEqual("no city trait recorded", PhoneTabsFormat.LedgerNoTraitSuffix);
            Assert.AreEqual("Ashford: Home Turf — heat -10% · XP +10%", PhoneTabsFormat.LedgerTraitLine("Ashford", "Home Turf — heat -10% · XP +10%"));
            Assert.AreEqual("Red Mesa: Boomtown — sale prices +15% · heat +15%", PhoneTabsFormat.LedgerTraitLine(" Red Mesa ", "  Boomtown — sale prices +15% · heat +15%  "));
            Assert.AreEqual("Ashford: no city trait recorded", PhoneTabsFormat.LedgerTraitLine("Ashford", ""));
            Assert.AreEqual("Ashford: no city trait recorded", PhoneTabsFormat.LedgerTraitLine("Ashford", null));
            Assert.AreEqual("Boomtown — sale prices +15%", PhoneTabsFormat.LedgerTraitLine("", "Boomtown — sale prices +15%"));
            Assert.AreEqual("", PhoneTabsFormat.LedgerTraitLine("", ""));
            Assert.AreEqual("", PhoneTabsFormat.LedgerTraitLine(null, null));
        }

        [Test]
        public void Ledger_DayLinesAndText()
        {
            Assert.AreEqual("Today · Day 3", PhoneTabsFormat.LedgerDayHeader(3));
            Assert.AreEqual("Today · Day 1", PhoneTabsFormat.LedgerDayHeader(0));
            Assert.AreEqual("Sales: $180 · 12 units", PhoneTabsFormat.LedgerSalesLine(180, 12));
            Assert.AreEqual("Sales: $0 · 0 units", PhoneTabsFormat.LedgerSalesLine(-4, -1));
            Assert.AreEqual("Other income: +$305 · Expenses: −$120", PhoneTabsFormat.LedgerFlowLine(305, 120));
            Assert.AreEqual("Other income: −$20 · Expenses: −$0", PhoneTabsFormat.LedgerFlowLine(-20, 0));
            Assert.AreEqual("Other income: +$0 · Expenses: −$120", PhoneTabsFormat.LedgerFlowLine(0, 120));
            Assert.AreEqual("Net: +$254", PhoneTabsFormat.LedgerNetLine(254));
            Assert.AreEqual("Net: −$30", PhoneTabsFormat.LedgerNetLine(-30));
            Assert.AreEqual("Net: $0", PhoneTabsFormat.LedgerNetLine(0));
            string text = PhoneTabsFormat.LedgerText("Clean $1,240 · Dirty $340 · Bank $2,000", "Tribute due Day 7 — $1,000 clean (3 days left)", 3,
                new List<string> { "Sales: $180 · 12 units", "Other income: +$305 · Expenses: −$120", "Net: +$254" });
            Assert.AreEqual("Clean $1,240 · Dirty $340 · Bank $2,000\nTribute due Day 7 — $1,000 clean (3 days left)\nToday · Day 3\nSales: $180 · 12 units\nOther income: +$305 · Expenses: −$120\nNet: +$254", text);
        }

        [Test]
        public void Ledger_TextCompositionAndEmpty()
        {
            Assert.AreEqual("The ledger is not open yet.", PhoneTabsFormat.LedgerText(null, null, 1, null));
            Assert.AreEqual("The ledger is not open yet.", PhoneTabsFormat.LedgerText("", "  ", 1, new List<string>()));
            Assert.AreEqual("Clean $10 · Dirty $0 · Bank $0\nTribute paid this week", PhoneTabsFormat.LedgerText("Clean $10 · Dirty $0 · Bank $0", "Tribute paid this week", 2, null));
            string withoutTribute = PhoneTabsFormat.LedgerText("Clean $10 · Dirty $0 · Bank $0", "", 2, null);
            Assert.AreEqual("Clean $10 · Dirty $0 · Bank $0", withoutTribute);
            string dayOnly = PhoneTabsFormat.LedgerText("", "", 4, new List<string> { "Sales: $5 · 1 units" });
            Assert.AreEqual("Today · Day 4\nSales: $5 · 1 units", dayOnly);
            // 5-arg overload: trait row sits after the tribute line and before "Today · Day n"
            string withTrait = PhoneTabsFormat.LedgerText("Clean $10 · Dirty $0 · Bank $0", "Tribute paid this week",
                "Ashford: Home Turf — heat -10% · XP +10%", 2, new List<string> { "Sales: $5 · 1 units" });
            Assert.AreEqual("Clean $10 · Dirty $0 · Bank $0\nTribute paid this week\nAshford: Home Turf — heat -10% · XP +10%\nToday · Day 2\nSales: $5 · 1 units", withTrait);
            // empty trait row is dropped -> identical to the 4-arg overload
            Assert.AreEqual(PhoneTabsFormat.LedgerText("Clean $10 · Dirty $0 · Bank $0", "Tribute paid this week", 2, null),
                PhoneTabsFormat.LedgerText("Clean $10 · Dirty $0 · Bank $0", "Tribute paid this week", "  ", 2, null));
            // only a trait row still renders (never the unavailable line)
            Assert.AreEqual("Ashford: no city trait recorded", PhoneTabsFormat.LedgerText("", "", "Ashford: no city trait recorded", 1, null));
            Assert.AreEqual("The ledger is not open yet.", PhoneTabsFormat.LedgerText(null, null, null, 1, null));
        }

        [Test]
        public void NullAndBogusInputsAreSafe()
        {
            Assert.AreEqual("", PhoneTabsFormat.TabWord(-5));
            Assert.AreEqual("", PhoneTabsFormat.TabWord(100));
            Assert.AreEqual("", PhoneTabsFormat.PageTitle(null == null ? -1 : 0));
            Assert.AreEqual("", PhoneTabsFormat.TabLabel(-3, true));
            Assert.AreEqual("", PhoneTabsFormat.PageNodeName(8));
            Assert.AreEqual("", PhoneTabsFormat.TabNodeName(-1));
            Assert.AreEqual("", PhoneTabsFormat.TabLabelNodeName(100));
            Assert.AreEqual("", PhoneTabsFormat.ProductLine(null, 0, 0));
            Assert.AreEqual("Products · 0 in hand", PhoneTabsFormat.ProductsHeader(-99));
            Assert.AreEqual(PhoneTabsFormat.NoDeliveriesLine, PhoneTabsFormat.DeliveriesText(-1, null));
            Assert.AreEqual(PhoneTabsFormat.NoDealersLine, PhoneTabsFormat.DealersText(null));
            Assert.AreEqual(0, PhoneTabsFormat.NextTab(0, 0));
            Assert.AreEqual("Messages · [A/D] tab · [Tab] close", PhoneTabsFormat.TabHint(-4));
        }
    }
}
#endif
