#if UNITY_EDITOR
// UNITY_EDITOR guard (same as MapScreenFormatTests / RecipeBenchTests): ContactsDossierFormat
// lives in Scripts/Gameplay/Economy (namespace Underlord.UI, assembly UL.Gameplay, pure BCL).
// Tools/CoreVerifier compiles Tests/EditMode/** without the gameplay assembly, so this file is
// compiled out there; Unity's EditMode Test Runner + the real-DLL EditMode csc check compile it in.
using System.Collections.Generic;
using NUnit.Framework;
using Underlord.UI;

namespace Underlord.Core.Tests
{
    /// <summary>Pure EditMode fixture for the Contacts &amp; Web Dossier formatter (PM T-53).</summary>
    [TestFixture]
    public class ContactsDossierFormatTests
    {
        private static ContactInput C(string id, string name, string kind, string family, string city, string status, int favor, int debt, int memory)
        {
            return new ContactInput
            {
                contactId = id, npcId = id, name = name, kind = kind, familyTag = family,
                cityId = city, cityName = city, status = status, favor = favor, debt = debt, bondMemory = memory, lastTick = 30
            };
        }

        [Test]
        public void Words_Tones_Filters_Pips_Detail()
        {
            Assert.AreEqual("CONTACTS & THE WEB", ContactsDossierFormat.Title);
            Assert.AreEqual("[W/S] contact \u00B7 [Q/E] filter \u00B7 [Esc] close", ContactsDossierFormat.Hint);
            Assert.AreEqual("All", ContactsDossierFormat.FilterLabel(ContactFilter.All));
            Assert.AreEqual("Crew", ContactsDossierFormat.FilterLabel(ContactFilter.Crew));
            Assert.AreEqual("All (68)", ContactsDossierFormat.TabLabel(ContactFilter.All, 68));
            Assert.AreEqual(ContactFilter.Rivals, ContactsDossierFormat.NextFilter(ContactFilter.Crew, 1));
            Assert.AreEqual(ContactFilter.All, ContactsDossierFormat.NextFilter(ContactFilter.Rivals, 1));
            Assert.AreEqual(ContactFilter.Crew, ContactsDossierFormat.FilterForKind("lieutenant"));
            Assert.AreEqual("Friendly", ContactsDossierFormat.StatusWord("friendly"));
            Assert.AreEqual("Unknown", ContactsDossierFormat.StatusWord("nope"));
            Assert.AreEqual(ContactStatusTone.Green, ContactsDossierFormat.StatusTone("friendly"));
            Assert.AreEqual(ContactStatusTone.Amber, ContactsDossierFormat.StatusTone("guarded"));
            Assert.AreEqual(ContactStatusTone.Amber, ContactsDossierFormat.StatusTone("bought"));
            Assert.AreEqual(ContactStatusTone.Red, ContactsDossierFormat.StatusTone("flipped"));
            Assert.AreEqual(ContactStatusTone.Muted, ContactsDossierFormat.StatusTone("unknown"));
            Assert.AreEqual("Flipped \u2014 your side of the table.", ContactsDossierFormat.StatusMeaning("flipped"));
            Assert.AreEqual("Crew", ContactsDossierFormat.KindWord("lieutenant"));
            Assert.AreEqual("C", ContactsDossierFormat.KindGlyph("lieutenant"));
            Assert.AreEqual("handler", ContactsDossierFormat.KindIconId("lieutenant"));
            Assert.AreEqual("O'Kane", ContactsDossierFormat.FamilyTag("okane"));
            Assert.AreEqual("\u2014", ContactsDossierFormat.FamilyTag(""));
            Assert.AreEqual("\u2460\u2461\u25CB", ContactsDossierFormat.BondPips(2, true));
            Assert.AreEqual("", ContactsDossierFormat.BondPips(2, false));
            Assert.AreEqual("Bond memory 2 / 3 \u2014 \u2461 The Favour (bought in)", ContactsDossierFormat.BondMemoryLine(2, true));
            Assert.AreEqual("+3 favour \u00B7 debt 2", ContactsDossierFormat.Extras(3, 2));
            Assert.AreEqual("debt 2", ContactsDossierFormat.Extras(0, 2));
            Assert.AreEqual("", ContactsDossierFormat.Extras(0, 0));
            Assert.AreEqual("Last seen: day 2", ContactsDossierFormat.LastSeenLine(30, 24));
            Assert.AreEqual("Last seen: \u2014", ContactsDossierFormat.LastSeenLine(0, 24));
            Assert.AreEqual("68 contacts \u00B7 5 friendly \u00B7 2 bought \u00B7 1 guarded \u00B7 0 flipped", ContactsDossierFormat.Subtitle(68, 5, 1, 2, 0));
            Assert.AreEqual("Contacts 57\u201368 of 68", ContactsDossierFormat.WindowLine(56, 68, 68));
            Assert.AreEqual(56, ContactsDossierFormat.WindowStart(67, 68, 12));
            Assert.AreEqual(ContactsDossierKey.NextFilter, ContactsDossierFormat.KeyAction("E", false));
            Assert.AreEqual(ContactsDossierKey.PrevFilter, ContactsDossierFormat.KeyAction("Q", false));
            Assert.AreEqual(ContactsDossierKey.Close, ContactsDossierFormat.KeyAction("Escape", false));
        }

        [Test]
        public void BuildView_Counts_Tabs_Window_Detail_And_Empty()
        {
            List<ContactInput> contacts = new List<ContactInput>
            {
                C("mac_tulley", "Cormac Tulley", "main", "okane", "Ashford", "friendly", 0, 0, 0),
                C("bridie_okane", "Bridie O'Kane", "bond", "okane", "Ashford", "friendly", 20, 0, 2),
                C("lt_01", "Lt. One", "lieutenant", "", "Millport", "guarded", 0, 3, 0),
                C("nem_01", "Don Marchetti", "nemesis", "", "Ashford", "flipped", 0, 2, 0)
            };
            Assert.AreEqual(2, ContactsDossierFormat.CountStatus(contacts, "friendly"));
            Assert.AreEqual(4, ContactsDossierFormat.CountForFilter(contacts, ContactFilter.All));
            Assert.AreEqual(1, ContactsDossierFormat.CountForFilter(contacts, ContactFilter.Bonds));

            ContactsDossierView view = ContactsDossierFormat.BuildView(contacts, ContactFilter.All, 1, 24);
            Assert.AreEqual("4 contacts \u00B7 2 friendly \u00B7 0 bought \u00B7 1 guarded \u00B7 1 flipped", view.subtitle);
            Assert.That(view.tabs, Is.EqualTo(new[] { "All (4)", "Mains (1)", "Bonds (1)", "Crew (1)", "Rivals (1)" }));
            Assert.AreEqual(4, view.rows.Count);
            Assert.IsTrue(view.rows[1].selected);
            Assert.AreEqual("+20 favour", view.rows[1].extras);
            Assert.AreEqual("\u2460\u2461\u25CB", view.rows[1].pips);
            Assert.AreEqual("Bond", view.detail.kindWord);
            Assert.AreEqual("Bond \u00B7 O'Kane \u00B7 Ashford", view.detail.kindLine);
            Assert.AreEqual("Friendly \u2014 an ally on your side.", view.detail.statusLine);
            Assert.AreEqual("Bond memory 2 / 3 \u2014 \u2461 The Favour (bought in)", view.detail.bondMemoryLine);
            Assert.AreEqual("Last seen: day 2", view.detail.lastSeenLine);
            Assert.AreEqual("Lt. One \u00B7 Millport \u00B7 Guarded", view.rows[2].line);

            ContactsDossierView rivals = ContactsDossierFormat.BuildView(contacts, ContactFilter.Rivals, 0, 24);
            Assert.AreEqual(1, rivals.filteredTotal);
            Assert.AreEqual(ContactStatusTone.Red, rivals.rows[0].tone);
            Assert.AreEqual("debt 2", rivals.rows[0].extras);

            ContactsDossierView none = ContactsDossierFormat.BuildView(contacts, ContactFilter.Rivals, 0, 24);
            Assert.AreEqual("", none.emptyLine);
            ContactsDossierView blank = ContactsDossierFormat.BuildView(null, ContactFilter.All, 0, 24);
            Assert.AreEqual("No contacts yet.", blank.emptyLine);
            Assert.AreEqual(0, blank.total);
            Assert.AreEqual(0, blank.rows.Count);

            List<ContactInput> many = new List<ContactInput>();
            for (int i = 0; i < 30; i++) many.Add(C("c" + i, "Contact " + i, "main", "", "Ashford", "unknown", 0, 0, 0));
            ContactsDossierView page2 = ContactsDossierFormat.BuildView(many, ContactFilter.All, 15, 24);
            Assert.AreEqual(12, page2.windowStart);
            Assert.AreEqual(24, page2.windowEnd);
            Assert.AreEqual(12, page2.rows[0].index);
            Assert.AreEqual("Contact 15", page2.detail.name);
            Assert.AreEqual(18, ContactsDossierFormat.WindowStart(29, 30, 12));
        }
    }
}
#endif
