using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    /// <summary>
    /// Phase 3 (v13) — Contacts &amp; Web Dossier: a contact registry derived at run time from
    /// the existing catalog data (plus the lieutenant roster already in the state):
    ///   mains       WorldCatalog.playableCharacters   (20)
    ///   bonds       WorldCatalog.bondCharacters       (16 — the 4 playable cross-links live in
    ///               playableCharacters only, so they are not listed twice)
    ///   lieutenants PlayerProgress.lieutenants        (26 — procedural roster from NewGame)
    ///   nemeses     WorldCatalog.nemeses              (6)
    /// = 68 distinct contacts on the seeded catalog (the "64-NPC graph" of the narrative docs
    /// counted 16 story bonds + 8 City Keepers + 40 linked NPCs, which are not seeded; the
    /// dossier lists what exists: 20 + 16 + 26 + 6 = 68).
    ///
    /// EnsureContacts(state, catalog): adds a ContactState for every registry entry not yet in
    /// WorldState.contacts (idempotent; keeps existing state). Called by GameManager at NewGame,
    /// LoadGame and after migrations.
    ///
    /// Refresh(state, cfg, catalog, tick, events): moves status / values from EXISTING gameplay
    /// (deterministic — no dice):
    ///   main        the player's own character -> friendly; another main: flipped when the
    ///               player controls their start city, met when the player is in that city now,
    ///               otherwise unknown; favor = 0, debt = 0.
    ///   bond        bondMemory 1 (recognition) when the player is in the bond's city or
    ///               controls it; 2 (the favour) when the player controls the city; 3 (the
    ///               truth) when the player controls the city AND Respect >= returnBondMemoryRespect.
    ///               status: memory >= 2 friendly, memory == 1 met, else unknown; favor = memory x 10.
    ///   lieutenant  active -> met (favor = loyalty, debt = grudge); quit -> guarded;
    ///               betrayed -> flipped; unassigned -> unknown.
    ///   nemesis     defeated -> flipped; a truce/cooldown hold (truceUntilTick > tick) -> bought;
    ///               otherwise guarded; favor = max(0, standing), debt = grudge.
    /// Only status transitions INTO met and INTO flipped are logged (contact_met /
    /// contact_flipped) so the feed stays quiet: at most two events per contact in a run.
    /// Returns true when anything changed.
    /// </summary>
    public static class ContactRules
    {
        public const int MaxBondMemory = 3;

        /// <summary>Adds every registry contact missing from WorldState.contacts. Returns how many were added.</summary>
        public static int EnsureContacts(WorldState state, WorldCatalog catalog)
        {
            if (state == null) return 0;
            if (state.contacts == null) state.contacts = new List<ContactState>();
            int added = 0;

            if (catalog != null && catalog.playableCharacters != null)
            {
                for (int i = 0; i < catalog.playableCharacters.Count; i++)
                {
                    PlayableCharacterData c = catalog.playableCharacters[i];
                    if (c == null || string.IsNullOrEmpty(c.id)) continue;
                    if (AddIfMissing(state.contacts, c.id, c.displayName, ContactKinds.Main, c.familyId, c.startCityId)) added++;
                }
            }
            if (catalog != null && catalog.bondCharacters != null)
            {
                for (int i = 0; i < catalog.bondCharacters.Count; i++)
                {
                    BondCharacterData b = catalog.bondCharacters[i];
                    if (b == null || string.IsNullOrEmpty(b.id)) continue;
                    string family = "";
                    if (catalog != null && !string.IsNullOrEmpty(b.ownedBy))
                    {
                        PlayableCharacterData owner = catalog.FindPlayableCharacter(b.ownedBy);
                        if (owner != null) family = owner.familyId ?? "";
                    }
                    if (AddIfMissing(state.contacts, b.id, b.displayName, ContactKinds.Bond, family, b.cityId)) added++;
                }
            }
            if (state.player != null && state.player.lieutenants != null)
            {
                for (int i = 0; i < state.player.lieutenants.Count; i++)
                {
                    LieutenantState lt = state.player.lieutenants[i];
                    if (lt == null || string.IsNullOrEmpty(lt.id)) continue;
                    if (AddIfMissing(state.contacts, lt.id, lt.name, ContactKinds.Lieutenant, "", lt.cityId)) added++;
                }
            }
            if (catalog != null && catalog.nemeses != null)
            {
                for (int i = 0; i < catalog.nemeses.Count; i++)
                {
                    NemesisData n = catalog.nemeses[i];
                    if (n == null || string.IsNullOrEmpty(n.id)) continue;
                    if (AddIfMissing(state.contacts, n.id, n.displayName, ContactKinds.Nemesis, "", n.homeCityId)) added++;
                }
            }
            return added;
        }

        private static bool AddIfMissing(List<ContactState> contacts, string id, string name, string kind, string familyTag, string cityId)
        {
            for (int i = 0; i < contacts.Count; i++)
            {
                ContactState c = contacts[i];
                if (c != null && c.contactId == id) return false;
            }
            ContactState entry = new ContactState();
            entry.contactId = id;
            entry.npcId = id;
            entry.name = name ?? id;
            entry.kind = kind;
            entry.familyTag = familyTag ?? "";
            entry.cityId = cityId ?? "";
            entry.status = ContactStatuses.Unknown;
            contacts.Add(entry);
            return true;
        }

        /// <summary>Refreshes every contact from the live state (see the class summary). Returns true when anything changed.</summary>
        public static bool Refresh(WorldState state, BalanceConfig cfg, WorldCatalog catalog, long tick, List<WorldEvent> events)
        {
            if (state == null || state.player == null || cfg == null) return false;
            if (state.contacts == null) return false; // roster not built yet (CreateNewState / LoadGame builds it)
            PlayerProgress p = state.player;
            bool changed = false;
            for (int i = 0; i < state.contacts.Count; i++)
            {
                ContactState c = state.contacts[i];
                if (c == null) continue;
                string status = c.status;
                int debt = c.debt;
                int favor = c.favor;
                int memory = c.bondMemory;
                string cityId = c.cityId;

                if (c.kind == ContactKinds.Main)
                {
                    if (!string.IsNullOrEmpty(p.characterId) && c.npcId == p.characterId)
                    {
                        status = ContactStatuses.Friendly;
                    }
                    else
                    {
                        bool owned = ControlsCity(state, c.cityId);
                        bool here = !string.IsNullOrEmpty(c.cityId) && p.currentCityId == c.cityId;
                        status = owned ? ContactStatuses.Flipped : (here ? ContactStatuses.Met : ContactStatuses.Unknown);
                    }
                    debt = 0;
                    favor = 0;
                    memory = 0;
                }
                else if (c.kind == ContactKinds.Bond)
                {
                    bool owned = ControlsCity(state, c.cityId);
                    bool here = !string.IsNullOrEmpty(c.cityId) && p.currentCityId == c.cityId;
                    memory = owned && p.respect >= cfg.returnBondMemoryRespect ? 3 : (owned ? 2 : (here ? 1 : 0));
                    status = memory >= 2 ? ContactStatuses.Friendly : (memory == 1 ? ContactStatuses.Met : ContactStatuses.Unknown);
                    favor = memory * 10;
                    debt = 0;
                }
                else if (c.kind == ContactKinds.Lieutenant)
                {
                    LieutenantState lt = FindLieutenant(p, c.npcId);
                    if (lt == null)
                    {
                        status = ContactStatuses.Unknown;
                        debt = 0;
                        favor = 0;
                    }
                    else
                    {
                        if (!string.IsNullOrEmpty(lt.cityId)) cityId = lt.cityId;
                        if (lt.status == LieutenantStatuses.Active) status = ContactStatuses.Met;
                        else if (lt.status == LieutenantStatuses.Quit) status = ContactStatuses.Guarded;
                        else if (lt.status == LieutenantStatuses.Betrayed) status = ContactStatuses.Flipped;
                        else status = ContactStatuses.Unknown;
                        favor = lt.loyalty;
                        debt = lt.grudge;
                    }
                    memory = 0;
                }
                else if (c.kind == ContactKinds.Nemesis)
                {
                    NemesisState n = FindNemesis(p, c.npcId);
                    if (n == null)
                    {
                        status = ContactStatuses.Guarded;
                        debt = 0;
                        favor = 0;
                    }
                    else
                    {
                        if (n.defeated) status = ContactStatuses.Flipped;
                        else if (n.truceUntilTick > tick) status = ContactStatuses.Bought;
                        else status = ContactStatuses.Guarded;
                        favor = n.standing > 0 ? n.standing : 0;
                        debt = n.grudge;
                    }
                    memory = 0;
                }
                else
                {
                    continue;
                }

                if (status != c.status || debt != c.debt || favor != c.favor || memory != c.bondMemory || cityId != c.cityId)
                {
                    bool becameMet = status == ContactStatuses.Met && c.status != ContactStatuses.Met;
                    bool becameFlipped = status == ContactStatuses.Flipped && c.status != ContactStatuses.Flipped;
                    c.status = status;
                    c.debt = debt;
                    c.favor = favor;
                    c.bondMemory = memory;
                    c.cityId = cityId ?? "";
                    c.lastTick = tick;
                    changed = true;
                    if (becameMet || becameFlipped)
                    {
                        string type = becameMet ? WorldEventTypes.ContactMet : WorldEventTypes.ContactFlipped;
                        string text = (becameMet ? "Contact made \u2014 " : "Contact flipped \u2014 ") + (string.IsNullOrEmpty(c.name) ? c.npcId : c.name) + ".";
                        WorldEvent evt = new WorldEvent(tick, c.cityId ?? "", type, OwnerIds.Player, c.npcId ?? "", text);
                        state.AddEvent(evt, cfg.maxEventLogEntries);
                        if (events != null) events.Add(evt);
                    }
                }
            }
            return changed;
        }

        /// <summary>The contact for an npc / character / lieutenant / nemesis id, or null.</summary>
        public static ContactState Find(WorldState state, string npcId)
        {
            if (state == null || state.contacts == null || string.IsNullOrEmpty(npcId)) return null;
            for (int i = 0; i < state.contacts.Count; i++)
            {
                ContactState c = state.contacts[i];
                if (c != null && (c.contactId == npcId || c.npcId == npcId)) return c;
            }
            return null;
        }

        /// <summary>How many contacts carry the given status.</summary>
        public static int CountWithStatus(WorldState state, string status)
        {
            if (state == null || state.contacts == null) return 0;
            int n = 0;
            for (int i = 0; i < state.contacts.Count; i++)
            {
                ContactState c = state.contacts[i];
                if (c != null && c.status == status) n++;
            }
            return n;
        }

        private static bool ControlsCity(WorldState state, string cityId)
        {
            if (string.IsNullOrEmpty(cityId)) return false;
            CityState city = state.FindCity(cityId);
            return city != null && city.ownerFactionId == OwnerIds.Player;
        }

        private static LieutenantState FindLieutenant(PlayerProgress p, string id)
        {
            if (p.lieutenants == null || string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < p.lieutenants.Count; i++)
            {
                LieutenantState lt = p.lieutenants[i];
                if (lt != null && lt.id == id) return lt;
            }
            return null;
        }

        private static NemesisState FindNemesis(PlayerProgress p, string id)
        {
            if (p.nemeses == null || string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < p.nemeses.Count; i++)
            {
                NemesisState n = p.nemeses[i];
                if (n != null && n.id == id) return n;
            }
            return null;
        }
    }
}
