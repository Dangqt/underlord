using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    /// <summary>Kinds of contact in the web dossier (WorldState.contacts).</summary>
    public static class ContactKinds
    {
        public const string Main = "main";             // one of the 20 playable mains
        public const string Bond = "bond";             // one of the 16 NPC bonds
        public const string Lieutenant = "lieutenant"; // one of the 26 lieutenants (roster in PlayerProgress.lieutenants)
        public const string Nemesis = "nemesis";       // one of the nemeses (catalog nemeses)

        public static bool IsKnown(string kind)
        {
            return kind == Main || kind == Bond || kind == Lieutenant || kind == Nemesis;
        }
    }

    /// <summary>Status words of a contact (the dossier always shows the word, never colour only).</summary>
    public static class ContactStatuses
    {
        public const string Unknown = "unknown";
        public const string Met = "met";
        public const string Friendly = "friendly";
        public const string Guarded = "guarded";
        public const string Bought = "bought";
        public const string Flipped = "flipped";

        public static bool IsKnown(string status)
        {
            return status == Unknown || status == Met || status == Friendly || status == Guarded || status == Bought || status == Flipped;
        }
    }

    /// <summary>
    /// Phase 3 (v13) — one contact in the web dossier (WorldState.contacts, flat list; built at
    /// NewGame / LoadGame by ContactRules.EnsureContacts from the catalog + the lieutenant
    /// roster, then moved by ContactRules.Refresh from existing gameplay).
    ///   contactId / npcId  the canonical id (character id, bond id, lieutenant id or nemesis id)
    ///   name               display name from the data
    ///   kind               ContactKinds: main / bond / lieutenant / nemesis
    ///   familyTag          "okane" | "beaumont" | "halloran" | "" (none)
    ///   cityId             the contact's city (home city / bond city / lieutenant post / nemesis city)
    ///   status             ContactStatuses: unknown / met / friendly / guarded / bought / flipped
    ///   debt, favor        integers moved by gameplay (see ContactRules.Refresh)
    ///   bondMemory         0..3 (bond contacts only: 1 recognition, 2 the favour, 3 the truth)
    ///   lastTick           tick of the last status / value change (0 = never)
    /// </summary>
    [Serializable]
    public class ContactState
    {
        public string contactId = "";
        public string npcId = "";
        public string name = "";
        public string kind = "";
        public string familyTag = "";
        public string cityId = "";
        public string status = ContactStatuses.Unknown;
        public int debt = 0;
        public int favor = 0;
        public int bondMemory = 0;
        public long lastTick = 0;
    }
}
