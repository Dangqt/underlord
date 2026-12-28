using System;
using System.Collections.Generic;
using NUnit.Framework;
using Underlord.Core;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// Phase 3 (schemaVersion 13) — Contacts &amp; Web Dossier: the contact registry built from
    /// the catalog (mains + bonds + lieutenant roster + nemeses), its status / favor / debt /
    /// bond-memory rules driven by existing gameplay, the contact_met / contact_flipped events,
    /// OnContactsChanged and the save / migration contract.
    /// </summary>
    [TestFixture]
    public class ContactRulesTests
    {
        private BalanceConfig _cfg;
        private WorldCatalog _catalog;

        [SetUp]
        public void SetUp()
        {
            GameEvents.Reset();
            _cfg = Slice.NewConfig();
            _cfg.rivalExpansionBaseChancePerMille = 0;
            _cfg.undercoverChancePerMille = 0;
            _cfg.curfewSuspicionPerTick = 0;
            _catalog = Slice.BuildCatalog();
            // A tiny cast: 3 mains (2 families), 2 NPC bonds, 1 bond living in the second city, 2 nemeses.
            _catalog.playableCharacters.Add(new PlayableCharacterData { id = "p_okane_a", displayName = "Ada O'Kane", familyId = "okane", startCityId = Slice.Ashford });
            _catalog.playableCharacters.Add(new PlayableCharacterData { id = "p_okane_b", displayName = "Bram O'Kane", familyId = "okane", startCityId = Slice.Ashford });
            _catalog.playableCharacters.Add(new PlayableCharacterData { id = "p_beaumont", displayName = "Bea Beaumont", familyId = "beaumont", startCityId = Slice.CityB });
            _catalog.bondCharacters.Add(new BondCharacterData { id = "bond_ash", displayName = "Ash Bond", cityId = Slice.Ashford, ownedBy = "p_okane_a" });
            _catalog.bondCharacters.Add(new BondCharacterData { id = "bond_city", displayName = "City Bond", cityId = Slice.CityB, ownedBy = "p_beaumont" });
            _catalog.nemeses.Add(new NemesisData { id = "nem_a", displayName = "Alpha Nemesis", homeCityId = Slice.Ashford });
            _catalog.nemeses.Add(new NemesisData { id = "nem_b", displayName = "Beta Nemesis", homeCityId = Slice.CityB });
        }

        [TearDown]
        public void TearDown()
        {
            GameEvents.Reset();
        }

        private GameManager NewGame(BalanceConfig cfg = null)
        {
            GameManager gm = new GameManager(cfg ?? _cfg, _catalog);
            gm.NewGame();
            return gm;
        }

        private void Refresh(GameManager gm, long tick = 8, List<WorldEvent> events = null)
        {
            ContactRules.Refresh(gm.State, gm.Config, _catalog, tick, events);
        }

        private static int CountLog(GameManager gm, string type)
        {
            int n = 0;
            for (int i = 0; i < gm.State.log.Count; i++) if (gm.State.log[i] != null && gm.State.log[i].type == type) n++;
            return n;
        }

        // ------------------------------------------------------------------ registry

        [Test]
        public void EnsureContacts_BuildsTheRosterFromTheCatalog_AndIsIdempotent()
        {
            GameManager gm = NewGame();
            List<ContactState> contacts = gm.State.contacts;
            Assert.AreEqual(3 + 2 + 26 + 2, contacts.Count, "3 mains + 2 bonds + 26 lieutenants + 2 nemeses");

            ContactState ada = gm.FindContact("p_okane_a");
            Assert.IsNotNull(ada);
            Assert.AreEqual("p_okane_a", ada.contactId);
            Assert.AreEqual("p_okane_a", ada.npcId);
            Assert.AreEqual("Ada O'Kane", ada.name);
            Assert.AreEqual(ContactKinds.Main, ada.kind);
            Assert.AreEqual("okane", ada.familyTag);
            Assert.AreEqual(Slice.Ashford, ada.cityId);

            ContactState bond = gm.FindContact("bond_city");
            Assert.IsNotNull(bond);
            Assert.AreEqual(ContactKinds.Bond, bond.kind);
            Assert.AreEqual("beaumont", bond.familyTag, "bond family comes from the main who owns the bond");
            Assert.AreEqual(Slice.CityB, bond.cityId);

            ContactState lt = gm.FindContact("lt_01");
            Assert.IsNotNull(lt);
            Assert.AreEqual(ContactKinds.Lieutenant, lt.kind);
            Assert.AreEqual("", lt.familyTag, "lieutenants carry no family tag");
            Assert.IsFalse(string.IsNullOrEmpty(lt.name));

            ContactState nem = gm.FindContact("nem_a");
            Assert.IsNotNull(nem);
            Assert.AreEqual(ContactKinds.Nemesis, nem.kind);
            Assert.AreEqual("Alpha Nemesis", nem.name);
            Assert.AreEqual(Slice.Ashford, nem.cityId);

            Assert.IsNull(gm.FindContact("nobody"));
            Assert.AreEqual(0, ContactRules.EnsureContacts(gm.State, _catalog), "second call adds nothing");
            Assert.AreEqual(3 + 2 + 26 + 2, gm.State.contacts.Count);
        }

        [Test]
        public void SeededRosterShape_Is20Playables_16Bonds_26Lieutenants_6Nemeses_68Contacts()
        {
            // Mirrors the seeded catalog: 20 playable mains + 16 NPC bonds (the 4 playable
            // cross-links live in playableCharacters only) + the 26-strong lieutenant roster +
            // 6 nemeses = 68 distinct contacts (the narrative "64-NPC graph" is 16 bonds + 8
            // keepers + 40 linked NPCs, which are not seeded content).
            WorldCatalog big = Slice.BuildCatalog();
            for (int i = 0; i < 20; i++) big.playableCharacters.Add(new PlayableCharacterData { id = "main_" + i, displayName = "Main " + i, familyId = i < 7 ? "okane" : (i < 14 ? "beaumont" : "halloran"), startCityId = Slice.Ashford });
            for (int i = 0; i < 16; i++) big.bondCharacters.Add(new BondCharacterData { id = "bond_" + i, displayName = "Bond " + i, cityId = Slice.Ashford, ownedBy = "main_" + i });
            for (int i = 0; i < 6; i++) big.nemeses.Add(new NemesisData { id = "nem_" + i, displayName = "Nem " + i, homeCityId = Slice.CityB });
            WorldState state = GameManager.CreateNewState(_cfg, big);
            Assert.AreEqual(20 + 16 + 26 + 6, state.contacts.Count, "68 contacts on the seeded-shaped catalog");
            int mains = 0, bonds = 0, lts = 0, nems = 0;
            for (int i = 0; i < state.contacts.Count; i++)
            {
                ContactState c = state.contacts[i];
                if (c.kind == ContactKinds.Main) mains++;
                else if (c.kind == ContactKinds.Bond) bonds++;
                else if (c.kind == ContactKinds.Lieutenant) lts++;
                else if (c.kind == ContactKinds.Nemesis) nems++;
            }
            Assert.AreEqual(20, mains);
            Assert.AreEqual(16, bonds);
            Assert.AreEqual(26, lts);
            Assert.AreEqual(6, nems);
        }

        // ------------------------------------------------------------------ mains

        [Test]
        public void Mains_OwnCharacterFriendly_OthersMetInTheirCity_ThenFlippedWhenControlled()
        {
            GameManager gm = NewGame();
            gm.State.player.characterId = "p_okane_a";
            gm.State.player.unlockedCityIds.Add(Slice.CityB);
            Refresh(gm);
            Assert.AreEqual(ContactStatuses.Friendly, gm.FindContact("p_okane_a").status, "own character is friendly");
            Assert.AreEqual(ContactStatuses.Met, gm.FindContact("p_okane_b").status, "same start city -> met");
            Assert.AreEqual(ContactStatuses.Unknown, gm.FindContact("p_beaumont").status, "not visited yet");

            int metBefore = CountLog(gm, WorldEventTypes.ContactMet);
            Assert.IsTrue(gm.Travel(Slice.CityB).success);
            Assert.AreEqual(ContactStatuses.Met, gm.FindContact("p_beaumont").status, "arriving in her city -> met (refresh on travel)");
            Assert.IsTrue(CountLog(gm, WorldEventTypes.ContactMet) > metBefore, "a contact_met event was logged");
            metBefore = CountLog(gm, WorldEventTypes.ContactMet);

            gm.GetCity(Slice.CityB).ownerFactionId = OwnerIds.Player;
            Refresh(gm);
            Assert.AreEqual(ContactStatuses.Flipped, gm.FindContact("p_beaumont").status, "her city controlled -> flipped");
            Assert.AreEqual(CountLog(gm, WorldEventTypes.ContactFlipped), 1, "one contact_flipped event");
            Refresh(gm);
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.ContactFlipped), "no duplicate event on the next refresh");
            Assert.AreEqual(metBefore, CountLog(gm, WorldEventTypes.ContactMet));
        }

        // ------------------------------------------------------------------ bonds

        [Test]
        public void Bond_MemoryWalksRecognitionFavourTruth()
        {
            GameManager gm = NewGame();
            ContactState ash = gm.FindContact("bond_ash");
            Assert.AreEqual(1, ash.bondMemory, "recognition: the player is in the bond's city at NewGame");
            Assert.AreEqual(ContactStatuses.Met, ash.status);
            Assert.AreEqual(10, ash.favor, "favor = memory x 10");
            Assert.AreEqual(0, ash.debt);
            Assert.AreEqual(0, gm.FindContact("bond_city").bondMemory, "the other city's bond is still unknown");

            gm.GetCity(Slice.Ashford).ownerFactionId = OwnerIds.Player;
            Refresh(gm, 9);
            Assert.AreEqual(2, ash.bondMemory, "the favour: the player controls her city");
            Assert.AreEqual(ContactStatuses.Friendly, ash.status);
            Assert.AreEqual(20, ash.favor);
            Assert.AreEqual(9L, ash.lastTick);

            gm.State.player.respect = _cfg.returnBondMemoryRespect;
            Refresh(gm, 10);
            Assert.AreEqual(3, ash.bondMemory, "the truth: city held + Respect >= returnBondMemoryRespect");
            Assert.AreEqual(ContactStatuses.Friendly, ash.status);
            Assert.AreEqual(30, ash.favor);
            Assert.IsTrue(_cfg.returnBondMemoryRespect > 0);

            gm.State.player.respect = 0;
            Refresh(gm, 11);
            Assert.AreEqual(2, ash.bondMemory, "losing Respect drops back to the favour beat");
        }

        [Test]
        public void Bond_ContactMet_IsLoggedOnce_AndRaised()
        {
            using (EventRecorder rec = new EventRecorder())
            {
                GameManager gm = NewGame();
                int changes = 0;
                Action handler = () => changes++;
                GameEvents.OnContactsChanged += handler;
                try
                {
                    Assert.AreEqual(1, CountEventsFor(gm, WorldEventTypes.ContactMet, "bond_ash"), "bond_ash met once at NewGame (logged in the state log)");
                    Assert.AreEqual(1, gm.FindContact("bond_ash").bondMemory);

                    gm.State.player.unlockedCityIds.Add(Slice.CityB);
                    Assert.IsTrue(gm.Travel(Slice.CityB).success);
                    Assert.AreEqual(ContactStatuses.Met, gm.FindContact("bond_city").status);
                    Assert.AreEqual(1, CountEventsFor(gm, WorldEventTypes.ContactMet, "bond_city"));
                    Assert.IsTrue(rec.WorldEvents.Exists(e => e != null && e.type == WorldEventTypes.ContactMet && e.targetId == "bond_city"),
                        "travelling raises the contact_met event on the bus");
                    Assert.AreEqual(1, CountEventsFor(gm, WorldEventTypes.ContactMet, "bond_ash"), "no second event for the same bond");
                    Assert.IsTrue(changes > 0, "OnContactsChanged raised when a contact changed");
                }
                finally
                {
                    GameEvents.OnContactsChanged -= handler;
                }
            }
        }

        // ------------------------------------------------------------------ lieutenants

        [Test]
        public void Lieutenant_StatusFollowsTheRoster()
        {
            GameManager gm = NewGame();
            ContactState lt = gm.FindContact("lt_01");
            Assert.AreEqual(ContactStatuses.Unknown, lt.status, "unassigned");
            Assert.AreEqual(gm.State.player.lieutenants[0].loyalty, lt.favor, "favor = loyalty");
            Assert.AreEqual(0, lt.debt);

            LieutenantState roster = gm.State.player.lieutenants[0];
            roster.status = LieutenantStatuses.Active;
            roster.cityId = Slice.Ashford;
            roster.loyalty = 77;
            roster.grudge = 12;
            Refresh(gm, 9);
            Assert.AreEqual(ContactStatuses.Met, lt.status, "active -> met");
            Assert.AreEqual(77, lt.favor);
            Assert.AreEqual(12, lt.debt);
            Assert.AreEqual(Slice.Ashford, lt.cityId, "the contact follows the lieutenant's post");

            roster.status = LieutenantStatuses.Quit;
            Refresh(gm, 10);
            Assert.AreEqual(ContactStatuses.Guarded, lt.status);

            roster.status = LieutenantStatuses.Betrayed;
            Refresh(gm, 11);
            Assert.AreEqual(ContactStatuses.Flipped, lt.status);
            Assert.AreEqual(1, CountEventsFor(gm, WorldEventTypes.ContactFlipped, "lt_01"));
        }

        // ------------------------------------------------------------------ nemeses

        [Test]
        public void Nemesis_Guarded_BoughtOnTruce_FlippedWhenDefeated()
        {
            GameManager gm = NewGame();
            ContactState nem = gm.FindContact("nem_a");
            Assert.AreEqual(ContactStatuses.Guarded, nem.status, "an active rival is guarded");
            Assert.AreEqual(0, nem.favor);

            NemesisState roster = null;
            for (int i = 0; i < gm.State.player.nemeses.Count; i++) if (gm.State.player.nemeses[i].id == "nem_a") roster = gm.State.player.nemeses[i];
            Assert.IsNotNull(roster);
            roster.truceUntilTick = 50;
            roster.standing = 20;
            roster.grudge = 35;
            Refresh(gm, 20);
            Assert.AreEqual(ContactStatuses.Bought, nem.status, "a truce buys the nemesis");
            Assert.AreEqual(20, nem.favor, "favor = max(0, standing)");
            Assert.AreEqual(35, nem.debt, "debt = grudge");

            roster.defeated = true;
            Refresh(gm, 60);
            Assert.AreEqual(ContactStatuses.Flipped, nem.status);
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.ContactFlipped));
            Assert.AreEqual(ContactStatuses.Guarded, gm.FindContact("nem_b").status);
        }

        // ------------------------------------------------------------------ refresh contract / events

        [Test]
        public void Refresh_IsIdempotent_AndReportsChanges()
        {
            GameManager gm = NewGame();
            List<WorldEvent> events = new List<WorldEvent>();
            Assert.IsFalse(ContactRules.Refresh(gm.State, _cfg, _catalog, 8, events), "NewGame already refreshed the roster");
            Assert.AreEqual(0, events.Count);
            gm.State.player.unlockedCityIds.Add(Slice.CityB);
            Assert.IsTrue(gm.Travel(Slice.CityB).success); // refresh happens on travel
            Assert.IsFalse(ContactRules.Refresh(gm.State, _cfg, _catalog, 9, events), "nothing left to change");
            Assert.AreEqual(0, events.Count);
        }

        [Test]
        public void CountWithStatus_CountsContacts()
        {
            GameManager gm = NewGame();
            gm.State.player.characterId = "p_okane_a"; // own character -> friendly
            Refresh(gm, 8);
            // friendly: own main (1) · met: the other Ashford main + bond_ash (2) ·
            // unknown: 26 unassigned lieutenants + the City B main + the City B bond (28) · guarded: the 2 nemeses.
            Assert.AreEqual(1, ContactRules.CountWithStatus(gm.State, ContactStatuses.Friendly));
            Assert.AreEqual(2, ContactRules.CountWithStatus(gm.State, ContactStatuses.Met));
            Assert.AreEqual(28, ContactRules.CountWithStatus(gm.State, ContactStatuses.Unknown));
            Assert.AreEqual(2, ContactRules.CountWithStatus(gm.State, ContactStatuses.Guarded));
            Assert.AreEqual(0, ContactRules.CountWithStatus(gm.State, ContactStatuses.Flipped));
            Assert.AreEqual(0, ContactRules.CountWithStatus(null, ContactStatuses.Met));
        }

        private static int CountEventsFor(GameManager gm, string type, string targetId)
        {
            int n = 0;
            for (int i = 0; i < gm.State.log.Count; i++)
            {
                WorldEvent e = gm.State.log[i];
                if (e != null && e.type == type && e.targetId == targetId) n++;
            }
            return n;
        }

        // ------------------------------------------------------------------ save / migration / normalise

        [Test]
        public void SaveRoundTrip_PreservesContacts()
        {
            MemorySaveStore store = new MemorySaveStore();
            FakeStateSerializer serializer = new FakeStateSerializer();
            SaveSystem saves = new SaveSystem(serializer, store);
            GameManager gm = new GameManager(_cfg, _catalog, saves);
            gm.NewGame();
            gm.GetCity(Slice.Ashford).ownerFactionId = OwnerIds.Player;
            gm.State.player.respect = _cfg.returnBondMemoryRespect;
            Refresh(gm, 12);

            Assert.IsTrue(saves.Save(gm.State), saves.LastError);
            SaveLoadResult result = saves.Load();
            Assert.IsTrue(result.success, result.error);
            Assert.IsFalse(result.migrated);
            Assert.AreEqual(StateSnapshot.Dump(gm.State), StateSnapshot.Dump(result.state), "v13 state with contacts round-trips deep-equal");
            ContactState bond = ContactRules.Find(result.state, "bond_ash");
            Assert.IsNotNull(bond);
            Assert.AreEqual(3, bond.bondMemory);
            Assert.AreEqual(ContactStatuses.Friendly, bond.status);
            Assert.AreEqual(30, bond.favor);
        }

        [Test]
        public void LoadGame_V12Save_GetsTheContactsRoster()
        {
            MemorySaveStore store = new MemorySaveStore();
            FakeStateSerializer serializer = new FakeStateSerializer();
            SaveSystem saves = new SaveSystem(serializer, store);
            WorldState old = GameManager.CreateNewState(_cfg, _catalog);
            old.schemaVersion = 12;
            old.contacts = new List<ContactState>();
            store.Slots["v12"] = serializer.Serialize(old);

            GameManager gm = new GameManager(_cfg, _catalog, saves);
            SaveLoadResult result = gm.LoadGame("v12");
            Assert.IsTrue(result.success, result.error);
            Assert.IsTrue(result.migrated);
            Assert.AreEqual(13, result.toSchemaVersion);
            Assert.AreEqual(3 + 2 + 26 + 2, gm.State.contacts.Count, "LoadGame rebuilds the roster from the catalog");
            Assert.AreEqual(ContactStatuses.Met, gm.FindContact("bond_ash").status);
        }

        [Test]
        public void Normalise_RepairsContacts()
        {
            WorldState state = GameManager.CreateNewState(_cfg, _catalog);
            state.contacts.Add(null);
            state.contacts.Add(new ContactState { contactId = "", npcId = "", status = "bogus", bondMemory = 9, kind = null });
            state.contacts.Add(new ContactState { contactId = "", npcId = "only_npc", name = null, status = null, bondMemory = -2, lastTick = -5, kind = null });
            state.contacts.Add(new ContactState { contactId = "x", npcId = "", name = "X", kind = ContactKinds.Main, status = ContactStatuses.Met, bondMemory = 3 });

            SaveMigration.Normalise(state);

            int count = state.contacts.Count;
            Assert.IsTrue(count >= 2);
            ContactState empty = ContactRules.Find(state, "only_npc");
            Assert.IsNotNull(empty, "npcId fills an empty contactId");
            Assert.AreEqual("only_npc", empty.contactId);
            Assert.AreEqual("", empty.name);
            Assert.AreEqual(ContactStatuses.Unknown, empty.status, "unknown status -> unknown");
            Assert.AreEqual(0, empty.bondMemory, "negative memory -> 0");
            Assert.AreEqual(0L, empty.lastTick, "negative tick -> 0");
            Assert.AreEqual("", empty.kind);
            ContactState fix = ContactRules.Find(state, "x");
            Assert.AreEqual("x", fix.npcId);
            Assert.AreEqual(ContactStatuses.Met, fix.status, "a known status is kept");
            Assert.IsFalse(state.contacts.Contains(null));

            WorldState again = GameManager.CreateNewState(_cfg, _catalog);
            again.contacts = null;
            again.player.returnTrack = null;
            SaveMigration.Normalise(again);
            Assert.IsNotNull(again.contacts);
            Assert.IsNotNull(again.player.returnTrack);
        }
    }
}
