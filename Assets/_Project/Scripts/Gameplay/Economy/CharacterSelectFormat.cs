using System;
using System.Collections.Generic;

namespace Underlord.UI
{
    /// <summary>
    /// Pure, engine-free copy + formatting for the character-select screen (the 20 playable
    /// characters of docs/narrative/story-bible.md sections 4-6). Same pattern as WarRoomFormat /
    /// SyndicateFormat: assembly UL.Gameplay, namespace Underlord.UI, BCL only (no UnityEngine,
    /// no Underlord.Core types) so the EditMode fixture and the offline verifiers test every
    /// line directly and the Unity scenes use it from UL.UI.
    ///
    /// The table below is the authoritative display copy for the 20 ids (id, name, role tag, age,
    /// family, start city, tier, standing band, skill, boon, bond, bio). The Core roster
    /// (WorldCatalog.playableCharacters, owned by Sal) decides which ids are offered and the
    /// run-start rules (start city unlock, characterId on PlayerProgress); the screen reads the
    /// roster from Core and the copy from here, so an unknown/absent Core roster shows
    /// ErrorDataNotLoaded and nothing is invented locally.
    ///
    /// Families: okane -> Spirits (Alcohol) [7], beaumont -> Gambling [7], halloran -> Botanicals
    /// (Bud) [6]. Start city + tier per character (T1..T6; stars cap at five). Model key for a
    /// character is Char_&lt;id&gt; (Resources/Characters/Char_&lt;id&gt;).
    /// </summary>
    public static class CharacterSelectFormat
    {
        // ------------------------------------------------------------------ frame copy

        public const string Kicker = "CHARACTER SELECT";
        public const string Title = "WHO IS COMING BACK?";
        public const string Subtitle = "Pick the one who takes the corridor — family, start city and boon.";
        /// <summary>Footer hint (runtime CSEL restyle): family · pick · jump · Start · Back.</summary>
        public const string NavHint = "[A/D] family · [W/S] pick · [1-3] jump · [Enter] Start · [Esc] Back";
        /// <summary>Alias of NavHint for the runtime footer.</summary>
        public const string FooterHint = NavHint;
        public const string BackLabel = "Back";
        public const string StartLabel = "Start";
        public const string ErrorNoSelection = "No character selected";
        public const string ErrorDataNotLoaded = "Character data not loaded";
        public const string ModelKeyPrefix = "Char_";
        public const int CharacterCount = 20;

        public const string FamilyOkane = "okane";
        public const string FamilyBeaumont = "beaumont";
        public const string FamilyHalloran = "halloran";

        public static readonly string[] FamilyIds = { FamilyOkane, FamilyBeaumont, FamilyHalloran };

        // ------------------------------------------------------------------ the 20 characters (story-bible sections 4-6)

        private sealed class Entry
        {
            public string id;
            public string name;
            public string role;
            public int age;
            public string family;
            public string cityId;
            public int tier;
            public string standingId;
            public string standingBand;
            public string standingNote;
            public string skill;
            public string boonName;
            public string boonDesc;
            public string bondName;
            public string bondCityId;
            public bool bondPlayable;
            public string bondNote;
            public string bio;

            public Entry(string id, string name, string role, int age, string family, string cityId, int tier,
                string standingId, string standingBand, string standingNote, string skill,
                string boonName, string boonDesc, string bondName, string bondCityId, bool bondPlayable, string bondNote, string bio)
            {
                this.id = id; this.name = name; this.role = role; this.age = age; this.family = family;
                this.cityId = cityId; this.tier = tier; this.standingId = standingId; this.standingBand = standingBand;
                this.standingNote = standingNote; this.skill = skill; this.boonName = boonName; this.boonDesc = boonDesc;
                this.bondName = bondName; this.bondCityId = bondCityId; this.bondPlayable = bondPlayable; this.bondNote = bondNote;
                this.bio = bio;
            }
        }

        private static readonly Entry[] Entries =
        {
            // ------------------------------------------------------------ O'KANE (7) - Spirits / Alcohol
            new Entry("mac_tulley", "Cormac \"Mac\" Tulley", "The Still Hand", 47, FamilyOkane, "ashford", 1,
                "bottom10", "Bottom 10%", "released last week after seven years, with $12 and a suit that no longer fits.",
                "Still-master (rusty)",
                "Still Hand", "the sweet-spot window on the pour/shake minigame is 15% wider; starts with one bottle of the old O'Kane wash.",
                "Bridie O'Kane", "ashford", true, "she knows the raid that took him",
                "Grew up two doors from the alley still and took the fall for the Caldera excise raid; he came home to a changed Ashford and a copper pot someone kept for him."),
            new Entry("bridie_okane", "Bridie O'Kane", "The Golden Distiller", 23, FamilyOkane, "ashford", 1,
                "top10", "Top 10%", "Siobhan's youngest granddaughter, a Cambridge chemistry doctorate, a trust fund and a laboratory with her name on the door.",
                "Chemistry PhD (never poured)",
                "Chemist's Palette", "product quality gains +10%; the still names every recipe variant at a glance.",
                "Griffin \"Griff\" Doyle", "ashford", false, "the cousin who really runs her still",
                "Groomed from twelve to take Siobhan's seat; the golden granddaughter has chosen the alley behind The Rusty Spur to prove she can build something with her own hands."),
            new Entry("tessa_mae_keenan", "Tessa Mae Keenan", "The Strip Bartender", 31, FamilyOkane, "city_b", 2,
                "bottom10", "Bottom 10%", "a single mother of a six-year-old, three months behind on rent, living in her car behind the Starlite.",
                "Bartender's memory",
                "Regulars", "the HUD shows a customer's budget and preference on approach; day sales +10%; starts with +10 Respect in Red Mesa.",
                "Rosalie \"Rosie\" Quintero", "city_b", false, "her old partner-in-shifts; keeps her daughter",
                "Poured drinks on the Strip for ten years and never owned ten percent of anything; back to open her own place with a kid in the back booth and a head full of what people want before they ask."),
            new Entry("roz_kavanagh", "Rosalind \"Roz\" Kavanagh", "The Dockman's Daughter", 44, FamilyOkane, "millport", 4,
                "middle", "Middle", "a union pension, a small house on the ridge, and a reputation that survives her.",
                "Union bookkeeper",
                "The Clipboard", "site buyouts cost 10% less; information from city fixers costs 25% less.",
                "Hattie Brennan", "millport", false, "the steward who trained her",
                "O'Kane's Millport shipping clerk for ten years; she reported the pension skim and found it ran through her own family — now back on the waterfront with a clipboard and a bus ticket."),
            new Entry("desmond_okane", "Desmond \"Dess\" O'Kane", "The Prodigal Grandson", 29, FamilyOkane, "st_jude", 3,
                "upper", "Upper", "the O'Kane name, a good education, and a bus ticket home to a requiem.",
                "Ex-seminarian (languages, persuasion)",
                "Confessional", "Respect gains +25%; Charm gates cost one rung less.",
                "Simone Beaumont", "st_jude", true, "the heiress who reads ledgers",
                "Siobhan's grandson, two years short of vows; back in the Parish for his father's requiem and to find out what really happened to him."),
            new Entry("jules_corrigan", "Julian \"Jules\" Corrigan", "The Campus Wholesaler", 58, FamilyOkane, "cedar_crest", 3,
                "middle", "Middle", "a modest house, a van, fifteen years of clean books.",
                "Lifelong salesman",
                "Frat Route", "night sales +10%; starts with a crate of bourbon and one known customer.",
                "Gwen Corrigan", "cedar_crest", false, "his ex-wife, the bookstore",
                "The O'Kanes' man in the college town for fifteen years; frozen out by a 'rounding error', back with one van, one loyal driver, and a memory for who still owes him."),
            new Entry("hart_winslow", "Hartley \"Hart\" Winslow", "The Old Lion", 70, FamilyOkane, "caldera", 5,
                "top10", "Top 10%", "a townhouse on the square, a Rolodex of every favour in the capital, and a name that still opens doors, disbarred or not.",
                "Statehouse lawyer",
                "Courtroom Read", "bribes and civic-pillar favours cost 15% less; starts with 20 Respect.",
                "Lavinia Cross", "caldera", false, "the court reporter who typed his trial",
                "The O'Kanes' lawyer at the statehouse for thirty years; at seventy, back in the capital with a bus ticket and the only thing he still knows how to do — walk into a room and know who is lying."),

            // ------------------------------------------------------------ BEAUMONT (7) - Gambling
            new Entry("dash_beaumont", "Dashiell \"Dash\" Beaumont", "The Crown Prince", 34, FamilyBeaumont, "city_b", 2,
                "top10", "Top 10%", "Céleste's eldest son; penthouses, cars, a coat-check job with the Commission that is really a vacation.",
                "Card prodigy / heir",
                "Cold Deck", "Spot-the-Tell windows are 15% more forgiving; starts with $100 and +10 Heat.",
                "Connie Duchamp", "caldera", true, "the cage boss who reads his numbers",
                "Born with a perfect memory for cards and a trust fund for everything else; with the allowance stopped, the house is not going to hand him the pot."),
            new Entry("simone_beaumont", "Simone Beaumont", "The Boat Queen's Daughter", 26, FamilyBeaumont, "st_jude", 3,
                "top10", "Top 10%", "her late father's riverboat gaming floor, a house in the Parish, and a name the gentry still answers to.",
                "Riverboat cage boss",
                "River Markers", "starts at 25 Respect; Charm gates cost 10% less.",
                "Desmond O'Kane", "st_jude", true, "the seminarian who knows the Parish",
                "Raised on the riverboats and trained to count a cash cage; back in the Parish with a bill of sale she intends to tear up."),
            new Entry("lorna_bouchard", "Lorna \"Lucky\" Bouchard", "The River Rat", 19, FamilyBeaumont, "millport", 4,
                "bottom10", "Bottom 10%", "no fixed address, a duffel bag, a bus ticket and a deck of cards that used to be her father's.",
                "Raw card-counting prodigy",
                "Second Deal", "the Card Stack (Click/Sort) minigame window is 15% wider; chips sell +10%.",
                "Etienne \"Et\" Landry", "millport", false, "the croupier who taught her father",
                "Could count a six-deck shoe before she could ride a bike; on the road with her father's deck, no references, no address and no fear."),
            new Entry("ezra_colton", "Ezra \"Preacher\" Colton", "The Banned Bookmaker", 62, FamilyBeaumont, "timberline", 1,
                "middle", "Middle", "a warm room, a little truck, a reputation as the best oddsman in the hills.",
                "Oddsman / bookmaker",
                "Long Odds", "night sales +10%; starts with a lucky token (one free retry of a failed minigame a day).",
                "Ruthie Callahan", "timberline", false, "the feed-store owner",
                "Ran the biggest sports book in the corridor until the Commission shut him down; Timberline has been home ever since."),
            new Entry("nicky_trevino", "Nicolette \"Nicky\" Trevino", "The Poker Society Fixer", 38, FamilyBeaumont, "cedar_crest", 3,
                "middle", "Middle", "a neat condo near campus, a 'consulting' invoice, and a reputation as the woman who plans the best nights in town.",
                "Event planner / room-reader",
                "Tell", "Spot-the-Tell windows are 15% wider; dialogue tells are hinted.",
                "Beckett \"Beck\" Shore", "cedar_crest", false, "the student host who runs her games",
                "Ran underground poker nights for the fraternities and the tech park's young money; back because the loosest tongues never left."),
            new Entry("connie_duchamp", "Constance \"Connie\" Duchamp", "The Cage Boss", 55, FamilyBeaumont, "caldera", 5,
                "upper", "Upper", "thirty years of cage money, a house in the capital, and a mind that can count a shoe of cards from across the room.",
                "Card-counter / cage boss",
                "Cage Sense", "house-edge scheme income +10%; Click/Sort minigame windows +10%.",
                "Sylvie Marchand", "caldera", false, "the bank teller's daughter",
                "Beaumont's cage boss and a card-counter who counted herself out of poverty; now in Caldera to run the family's capital card room."),
            new Entry("milo_fang", "Milo Fang", "The Bet-Taker", 21, FamilyBeaumont, "new_york", 6,
                "bottom10", "Bottom 10%", "raised in the back of his sister's laundromat, no degree, a head for odds and a bus ticket.",
                "Street odds",
                "Bookie's Ear", "the world feed reveals extra intel each day; night sales +10%.",
                "Romy Fang", "new_york", false, "his sister, the laundry",
                "The Beaumonts' runner in the old neighbourhood; sent back to New York with $50 and a smile by the same people who once paid him to stand on the corner."),

            // ------------------------------------------------------------ HALLORAN (6) - Botanicals / Bud
            new Entry("wren_halloran", "Wren Halloran", "The Heir Apparent", 25, FamilyHalloran, "timberline", 1,
                "top10", "Top 10%", "Maeve's chosen granddaughter, a Cedar Crest botany degree, a trust fund and a bunker with her name on the lease.",
                "Botanist (degree)",
                "Botany Degree", "harvested herb quality +10%; starts knowing one extra Bud recipe.",
                "Tansy Halloran", "timberline", false, "her cousin and apprentice",
                "Came back from a year abroad to take the reins and found her name on a lease she never signed; the mountain is watching whether the degree can do the work."),
            new Entry("joe_teller", "Josiah \"Joe\" Teller", "The Old Grower", 66, FamilyHalloran, "ashford", 1,
                "lower", "Lower", "a bad back, a rented room and a county record; the family treats him as a relic.",
                "Veteran grower",
                "The Old Rooms", "grow-site purchases cost 10% less; starts with one free grow-room upgrade.",
                "Abel Teller", "ashford", false, "his grandson, the laundry boy",
                "An old Halloran grower from the first bunker days; back in Ashford with a bad back and an encyclopedic knowledge of its forgotten rooms."),
            new Entry("ines_montoya", "Ines Montoya", "The Dockside Chemist", 36, FamilyHalloran, "millport", 4,
                "bottom10", "Bottom 10%", "an immigrant with no savings, a broken contract, a duffel bag of lab notes and a bus ticket to the only port that will have her.",
                "Extraction chemist",
                "Chemist's Kit", "the first batch of any recipe gains +1 quality tier; starts with a free lab-kit upgrade.",
                "Beatriz \"Trix\" Salazar", "millport", false, "the crane operator with the keys",
                "Ran the extraction lab in a Millport container yard until the Red Lotus Triad made her redundant; back at the docks with one lab kit and a grudge."),
            new Entry("sy_mcallister", "Silas \"Sy\" McAllister", "The Bunker Runner", 61, FamilyHalloran, "timberline", 1,
                "lower", "Lower", "a trailer at the foot of the pass, a bad knee and a county record for a raid he was only driving through.",
                "Mountain guide / runner",
                "Pass Runner", "convoys and travel take 1 tick less (minimum 1); smuggling risk -10%.",
                "Tamsin \"Tam\" Weir", "timberline", false, "The Last Chance's owner",
                "A mountain guide who ran grow crates over the snowbound pass for twenty years; back at sixty-one to clear his name on the most valuable road in the corridor."),
            new Entry("priya_raman", "Priya Raman", "The Disgraced Professor", 33, FamilyHalloran, "cedar_crest", 3,
                "upper", "Upper", "a tenure-track lab, a good address, a bright future — until the college took it all back.",
                "Research biochemist",
                "Lab Method", "bonus effect / mutation chance +10% on new recipes; starts with one recipe card.",
                "Kiran Raman", "cedar_crest", false, "her brother, the grad student",
                "A young biochemist whose lab was quietly shut down; back in Cedar Crest running a tiny grow shop off-campus and waiting for the university to blink."),
            new Entry("mo_baptiste", "Moreau \"Mo\" Baptiste", "The Pantry Chef", 49, FamilyHalloran, "new_york", 6,
                "middle", "Middle", "a good apartment, a lifelong trade, a name whispered in the right kitchens.",
                "Pantry chef / botanist",
                "Rare Palate", "all products sell +10%; starts with a quality ingredient.",
                "Imelda \"Mel\" Osei", "new_york", false, "the garden lawyer",
                "The Hallorans' East Coast pantry chef who supplied the Commission's own kitchen; back in New York with a key to a closed community garden and a grudge five years in the growing.")
        };

        private static readonly Dictionary<string, Entry> ById = BuildIndex();

        private static Dictionary<string, Entry> BuildIndex()
        {
            Dictionary<string, Entry> map = new Dictionary<string, Entry>(StringComparer.Ordinal);
            for (int i = 0; i < Entries.Length; i++) map[Entries[i].id] = Entries[i];
            return map;
        }

        private static Entry FindEntry(string id)
        {
            string key = id == null ? "" : id.Trim();
            Entry e;
            return ById.TryGetValue(key, out e) ? e : null;
        }

        private static string CityName(string cityId)
        {
            switch (cityId)
            {
                case "ashford": return "Ashford";
                case "city_b": return "Red Mesa";
                case "millport": return "Millport";
                case "st_jude": return "St. Jude Parish";
                case "timberline": return "Timberline";
                case "cedar_crest": return "Cedar Crest";
                case "caldera": return "Caldera City";
                case "new_york": return "New York";
                default: return cityId ?? "";
            }
        }

        // ------------------------------------------------------------------ roster / ids

        /// <summary>All 20 ids in roster order (O'Kane 7, Beaumont 7, Halloran 6).</summary>
        public static string[] AllIds()
        {
            string[] ids = new string[Entries.Length];
            for (int i = 0; i < Entries.Length; i++) ids[i] = Entries[i].id;
            return ids;
        }

        /// <summary>True when `characterId` is one of the 20 story-bible ids.</summary>
        public static bool IsValid(string characterId)
        {
            return FindEntry(characterId) != null;
        }

        /// <summary>0-based roster index of a character id, or -1 when unknown.</summary>
        public static int RosterIndex(string characterId)
        {
            string key = characterId == null ? "" : characterId.Trim();
            for (int i = 0; i < Entries.Length; i++) if (Entries[i].id == key) return i;
            return -1;
        }

        /// <summary>The id at roster index (clamped 0..19); "" out of range.</summary>
        public static string IdAt(int rosterIndex)
        {
            if (rosterIndex < 0 || rosterIndex >= Entries.Length) return "";
            return Entries[rosterIndex].id;
        }

        /// <summary>Resources key of the character model: "Char_&lt;id&gt;" ("" for empty input).</summary>
        public static string ModelKey(string characterId)
        {
            string id = characterId == null ? "" : characterId.Trim();
            return id.Length == 0 ? "" : ModelKeyPrefix + id;
        }

        // ------------------------------------------------------------------ families

        /// <summary>"O'Kane" / "Beaumont" / "Halloran"; "" for unknown.</summary>
        public static string FamilyName(string familyId)
        {
            switch (familyId == null ? "" : familyId.Trim().ToLowerInvariant())
            {
                case "okane": return "O'Kane";
                case "beaumont": return "Beaumont";
                case "halloran": return "Halloran";
                default: return "";
            }
        }

        /// <summary>"Spirits (Alcohol)" / "Gambling" / "Botanicals (Bud)"; "" for unknown.</summary>
        public static string FamilyScheme(string familyId)
        {
            switch (familyId == null ? "" : familyId.Trim().ToLowerInvariant())
            {
                case "okane": return "Spirits (Alcohol)";
                case "beaumont": return "Gambling";
                case "halloran": return "Botanicals (Bud)";
                default: return "";
            }
        }

        /// <summary>0..2 for okane/beaumont/halloran, -1 for unknown.</summary>
        public static int FamilyIndex(string familyId)
        {
            string id = familyId == null ? "" : familyId.Trim().ToLowerInvariant();
            for (int i = 0; i < FamilyIds.Length; i++) if (FamilyIds[i] == id) return i;
            return -1;
        }

        /// <summary>The family id of a character ("" for unknown).</summary>
        public static string FamilyOf(string characterId)
        {
            Entry e = FindEntry(characterId);
            return e == null ? "" : e.family;
        }

        /// <summary>Number of characters in a family: okane 7, beaumont 7, halloran 6; 0 for unknown.</summary>
        public static int FamilyCount(string familyId)
        {
            string id = familyId == null ? "" : familyId.Trim().ToLowerInvariant();
            int n = 0;
            for (int i = 0; i < Entries.Length; i++) if (Entries[i].family == id) n++;
            return n;
        }

        /// <summary>The character ids of a family, in roster order.</summary>
        public static string[] FamilyMembers(string familyId)
        {
            string id = familyId == null ? "" : familyId.Trim().ToLowerInvariant();
            List<string> ids = new List<string>();
            for (int i = 0; i < Entries.Length; i++) if (Entries[i].family == id) ids.Add(Entries[i].id);
            return ids.ToArray();
        }

        /// <summary>First roster index of a family, or -1 for unknown.</summary>
        public static int FamilyStartIndex(string familyId)
        {
            string id = familyId == null ? "" : familyId.Trim().ToLowerInvariant();
            for (int i = 0; i < Entries.Length; i++) if (Entries[i].family == id) return i;
            return -1;
        }

        /// <summary>Column header: "O'KANE — 7 playable · Spirits (Alcohol)"; "" for unknown.</summary>
        public static string FamilyHeader(string familyId)
        {
            return FamilyHeader(familyId, FamilyCount(familyId));
        }

        /// <summary>Column header from the table's family name/scheme and an explicit count (e.g. the Core roster's column count).</summary>
        public static string FamilyHeader(string familyId, int count)
        {
            string name = FamilyName(familyId);
            if (name.Length == 0) return "";
            return name.ToUpperInvariant() + " — " + (count < 0 ? 0 : count) + " playable · " + FamilyScheme(familyId);
        }

        /// <summary>"Main scheme: Spirits (Alcohol)"; "" for unknown.</summary>
        public static string FamilySchemeLine(string familyId)
        {
            string scheme = FamilyScheme(familyId);
            return scheme.Length == 0 ? "" : "Main scheme: " + scheme;
        }

        // ------------------------------------------------------------------ per-character fields

        /// <summary>Display name as printed on the card ("Cormac \"Mac\" Tulley"); "" for unknown.</summary>
        public static string DisplayName(string characterId)
        {
            Entry e = FindEntry(characterId);
            return e == null ? "" : e.name;
        }

        /// <summary>Role tag ("The Still Hand"); "" for unknown.</summary>
        public static string RoleTag(string characterId)
        {
            Entry e = FindEntry(characterId);
            return e == null ? "" : e.role;
        }

        /// <summary>Age in years (0 for unknown).</summary>
        public static int Age(string characterId)
        {
            Entry e = FindEntry(characterId);
            return e == null ? 0 : e.age;
        }

        /// <summary>"Spirits (Alcohol)" / "Gambling" / "Botanicals (Bud)" from the character's family; "" for unknown.</summary>
        public static string SchemeOf(string characterId)
        {
            Entry e = FindEntry(characterId);
            return e == null ? "" : FamilyScheme(e.family);
        }

        /// <summary>Start city id (ashford, city_b, millport, st_jude, timberline, cedar_crest, caldera, new_york); "" for unknown.</summary>
        public static string StartCityId(string characterId)
        {
            Entry e = FindEntry(characterId);
            return e == null ? "" : e.cityId;
        }

        /// <summary>Start city display name ("Ashford", "Red Mesa", "St. Jude Parish", ...); "" for unknown.</summary>
        public static string StartCityName(string characterId)
        {
            Entry e = FindEntry(characterId);
            return e == null ? "" : CityName(e.cityId);
        }

        /// <summary>Difficulty tier 1..6 (0 for unknown).</summary>
        public static int Tier(string characterId)
        {
            Entry e = FindEntry(characterId);
            return e == null ? 0 : e.tier;
        }

        /// <summary>Star string for a tier: T1 "★", T2 "★★", T3 "★★★", T4 "★★★★", T5+ "★★★★★"; "" for &lt;= 0.</summary>
        public static string Stars(int tier)
        {
            if (tier <= 0) return "";
            int n = tier > 5 ? 5 : tier;
            string s = "";
            for (int i = 0; i < n; i++) s += "\u2605";
            return s;
        }

        /// <summary>"T1 ★" .. "T6 ★★★★★"; "" for unknown.</summary>
        public static string TierLabel(string characterId)
        {
            Entry e = FindEntry(characterId);
            if (e == null) return "";
            return "T" + e.tier + " " + Stars(e.tier);
        }

        /// <summary>Standing band id: bottom10 / lower / middle / upper / top10; "" for unknown.</summary>
        public static string StandingId(string characterId)
        {
            Entry e = FindEntry(characterId);
            return e == null ? "" : e.standingId;
        }

        /// <summary>Standing band: Bottom 10% / Lower / Middle / Upper / Top 10%; "" for unknown.</summary>
        public static string StandingBand(string characterId)
        {
            Entry e = FindEntry(characterId);
            return e == null ? "" : e.standingBand;
        }

        /// <summary>One-line standing colour ("released last week after seven years, ...").</summary>
        public static string StandingNote(string characterId)
        {
            Entry e = FindEntry(characterId);
            return e == null ? "" : e.standingNote;
        }

        /// <summary>Core skill ("Still-master (rusty)").</summary>
        public static string Skill(string characterId)
        {
            Entry e = FindEntry(characterId);
            return e == null ? "" : e.skill;
        }

        /// <summary>Start boon name ("Still Hand").</summary>
        public static string BoonName(string characterId)
        {
            Entry e = FindEntry(characterId);
            return e == null ? "" : e.boonName;
        }

        /// <summary>Start boon effect line.</summary>
        public static string BoonDesc(string characterId)
        {
            Entry e = FindEntry(characterId);
            return e == null ? "" : e.boonDesc;
        }

        /// <summary>Bonded side character name ("Bridie O'Kane").</summary>
        public static string BondName(string characterId)
        {
            Entry e = FindEntry(characterId);
            return e == null ? "" : e.bondName;
        }

        /// <summary>City id where the bond lives ("" for unknown).</summary>
        public static string BondCityId(string characterId)
        {
            Entry e = FindEntry(characterId);
            return e == null ? "" : e.bondCityId;
        }

        /// <summary>True when the bond is one of the four playable cross-links (Mac -> Bridie, Dess <-> Simone, Dash -> Connie).</summary>
        public static bool BondIsPlayable(string characterId)
        {
            Entry e = FindEntry(characterId);
            return e != null && e.bondPlayable;
        }

        /// <summary>Bio line.</summary>
        public static string Bio(string characterId)
        {
            Entry e = FindEntry(characterId);
            return e == null ? "" : e.bio;
        }

        // ------------------------------------------------------------------ view-model + Core overlay

        /// <summary>Pure card view-model: the display fields of one character (built from the table or overlaid with Core's PlayableCharacterData fields by the screen).</summary>
        public sealed class CharacterCard
        {
            public string id = "";
            public string name = "";
            public string roleTag = "";
            public int age = 0;
            public string familyName = "";
            public string scheme = "";
            public string cityName = "";
            public int tier = 0;
            public string standingId = "";
            public string standingBand = "";
            public string standingLine = "";
            public string skill = "";
            public string boonName = "";
            public string boonDesc = "";
            public string bondName = "";
            public string bondCityName = "";
            public bool bondPlayable = false;
            public string bondNote = "";
            public string bio = "";
            public bool valid = false;
        }

        /// <summary>Card from the story-bible table; an empty (invalid) card for an unknown id.</summary>
        public static CharacterCard CardOf(string characterId)
        {
            Entry e = FindEntry(characterId);
            CharacterCard c = new CharacterCard();
            if (e == null) { c.id = characterId == null ? "" : characterId.Trim(); return c; }
            c.id = e.id;
            c.name = e.name;
            c.roleTag = e.role;
            c.age = e.age;
            c.familyName = FamilyName(e.family);
            c.scheme = FamilyScheme(e.family);
            c.cityName = CityName(e.cityId);
            c.tier = e.tier;
            c.standingId = e.standingId;
            c.standingBand = e.standingBand;
            c.standingLine = e.standingNote;
            c.skill = e.skill;
            c.boonName = e.boonName;
            c.boonDesc = e.boonDesc;
            c.bondName = e.bondName;
            c.bondCityName = CityName(e.bondCityId);
            c.bondPlayable = e.bondPlayable;
            c.bondNote = e.bondNote;
            c.bio = e.bio;
            c.valid = true;
            return c;
        }

        /// <summary>Standing band id from its word ("Bottom 10%" -> bottom10, "Lower", "Middle", "Upper", "Top 10%"); "" when unknown.</summary>
        public static string StandingIdFromBand(string standingBand)
        {
            switch ((standingBand ?? "").Trim().ToLowerInvariant())
            {
                case "bottom 10%": return "bottom10";
                case "lower": return "lower";
                case "middle": return "middle";
                case "upper": return "upper";
                case "top 10%": return "top10";
                default: return "";
            }
        }

        /// <summary>
        /// Builds a card from Core's PlayableCharacterData fields (strings/ints only, so this file
        /// stays Core-free): every non-empty incoming value wins, everything missing falls back to
        /// the story-bible table entry for the same id. The screen reads the roster and the fields
        /// from WorldCatalog.playableCharacters and passes them here.
        /// </summary>
        public static CharacterCard Resolve(string characterId, string name, string roleTag, int age,
            string familyDisplay, string scheme, string cityDisplay, int tier,
            string standingBand, string standingLine, string skill,
            string boonName, string boonDesc, string bondName, string bondCityDisplay, bool bondPlayable, string bondNote, string bio)
        {
            CharacterCard c = CardOf(characterId);
            c.name = Pick(name, c.name);
            c.roleTag = Pick(roleTag, c.roleTag);
            c.age = age > 0 ? age : c.age;
            c.familyName = Pick(familyDisplay, c.familyName);
            c.scheme = Pick(scheme, c.scheme);
            c.cityName = Pick(cityDisplay, c.cityName);
            c.tier = tier > 0 ? tier : c.tier;
            c.standingBand = Pick(standingBand, c.standingBand);
            c.standingId = StandingIdFromBand(c.standingBand);
            if (c.standingId.Length == 0) c.standingId = CardOf(characterId).standingId;
            c.standingLine = Pick(standingLine, c.standingLine);
            c.skill = Pick(skill, c.skill);
            c.boonName = Pick(boonName, c.boonName);
            c.boonDesc = Pick(boonDesc, c.boonDesc);
            c.bondName = Pick(bondName, c.bondName);
            c.bondCityName = Pick(bondCityDisplay, c.bondCityName);
            c.bondPlayable = bondPlayable || c.bondPlayable;
            c.bondNote = Pick(bondNote, c.bondNote);
            c.bio = Pick(bio, c.bio);
            c.valid = c.id.Length > 0 && c.name.Length > 0;
            return c;
        }

        private static string Pick(string value, string fallback)
        {
            string v = value == null ? "" : value.Trim();
            return v.Length > 0 ? v : fallback;
        }

        // ------------------------------------------------------------------ card / row lines (card overloads)

        /// <summary>"&gt; Cormac "Mac" Tulley · The Still Hand" (name · role tag, "&gt; " when selected).</summary>
        public static string TitleLine(CharacterCard card, bool selected)
        {
            if (card == null || card.name.Length == 0) return "";
            string role = card.roleTag ?? "";
            return (selected ? "> " : "") + card.name + (role.Length > 0 ? " · " + role : "");
        }

        /// <summary>"47 · O'Kane · Spirits (Alcohol)" (age · family · scheme).</summary>
        public static string MetaLine(CharacterCard card)
        {
            if (card == null) return "";
            string line = card.age > 0 ? card.age.ToString() : "";
            if (card.familyName.Length > 0) line += (line.Length > 0 ? " · " : "") + card.familyName;
            if (card.scheme.Length > 0) line += (line.Length > 0 ? " · " : "") + card.scheme;
            return line;
        }

        /// <summary>"Start: Ashford · T1 ★".</summary>
        public static string StartLine(CharacterCard card)
        {
            if (card == null || card.tier <= 0) return "";
            return "Start: " + (card.cityName ?? "") + " · T" + card.tier + " " + Stars(card.tier);
        }

        /// <summary>"Standing: Bottom 10% — released last week after seven years, ...".</summary>
        public static string StandingLine(CharacterCard card)
        {
            if (card == null || card.standingBand.Length == 0) return "";
            string line = "Standing: " + card.standingBand;
            if (card.standingLine.Length > 0) line += " — " + card.standingLine;
            return line;
        }

        /// <summary>"Skill: Still-master (rusty)".</summary>
        public static string SkillLine(CharacterCard card)
        {
            if (card == null || card.skill.Length == 0) return "";
            return "Skill: " + card.skill;
        }

        /// <summary>"Boon — Still Hand: the sweet-spot window ...".</summary>
        public static string BoonLine(CharacterCard card)
        {
            if (card == null || card.boonName.Length == 0) return "";
            string line = "Boon — " + card.boonName;
            if (card.boonDesc.Length > 0) line += ": " + card.boonDesc;
            return line;
        }

        /// <summary>"Bond: Bridie O'Kane · Ashford · playable cross-link — she knows the raid that took him".</summary>
        public static string BondLine(CharacterCard card)
        {
            if (card == null || card.bondName.Length == 0) return "";
            string kind = card.bondPlayable ? "playable cross-link" : "NPC";
            string city = card.bondCityName ?? "";
            string line = "Bond: " + card.bondName + (city.Length > 0 ? " · " + city : "") + " · " + kind;
            if (card.bondNote.Length > 0) line += " — " + card.bondNote;
            return line;
        }

        /// <summary>"Role: The Still Hand".</summary>
        public static string RoleLine(CharacterCard card)
        {
            if (card == null || card.roleTag.Length == 0) return "";
            return "Role: " + card.roleTag;
        }

        /// <summary>Single-line list row: "&gt; Cormac "Mac" Tulley · The Still Hand | 47 · O'Kane · Spirits (Alcohol) | Start: Ashford · T1 ★ | Bottom 10%".</summary>
        public static string RowLine(CharacterCard card, bool selected)
        {
            if (card == null || card.name.Length == 0) return "";
            string line = TitleLine(card, selected) + " | " + MetaLine(card) + " | " + StartLine(card) + " | " + (card.standingBand ?? "");
            return line;
        }

        /// <summary>The eight card lines in display order: title, meta, start, standing, skill, boon, bond, bio.</summary>
        public static string[] CardLines(CharacterCard card, bool selected)
        {
            if (card == null || card.name.Length == 0) return new string[0];
            return new[]
            {
                TitleLine(card, selected),
                MetaLine(card),
                StartLine(card),
                StandingLine(card),
                SkillLine(card),
                BoonLine(card),
                BondLine(card),
                card.bio ?? ""
            };
        }

        // ------------------------------------------------------------------ card / row lines (id overloads, story-bible table)

        /// <summary>"Cormac "Mac" Tulley · The Still Hand" with a "> " marker when selected.</summary>
        public static string TitleLine(string characterId, bool selected)
        {
            return TitleLine(CardOf(characterId), selected);
        }

        /// <summary>"47 · O'Kane · Spirits (Alcohol)" (age · family · scheme).</summary>
        public static string MetaLine(string characterId)
        {
            return MetaLine(CardOf(characterId));
        }

        /// <summary>"Start: Ashford · T1 ★".</summary>
        public static string StartLine(string characterId)
        {
            return StartLine(CardOf(characterId));
        }

        /// <summary>"Standing: Bottom 10% — released last week after seven years, with $12 and a suit that no longer fits."</summary>
        public static string StandingLine(string characterId)
        {
            return StandingLine(CardOf(characterId));
        }

        /// <summary>"Skill: Still-master (rusty)".</summary>
        public static string SkillLine(string characterId)
        {
            return SkillLine(CardOf(characterId));
        }

        /// <summary>"Boon — Still Hand: the sweet-spot window on the pour/shake minigame is 15% wider; ..."</summary>
        public static string BoonLine(string characterId)
        {
            return BoonLine(CardOf(characterId));
        }

        /// <summary>"Bond: Bridie O'Kane · Ashford · playable cross-link — she knows the raid that took him".</summary>
        public static string BondLine(string characterId)
        {
            return BondLine(CardOf(characterId));
        }

        /// <summary>"Role: The Still Hand" (optional header line).</summary>
        public static string RoleLine(string characterId)
        {
            return RoleLine(CardOf(characterId));
        }

        /// <summary>Single-line list row: "&gt; Cormac "Mac" Tulley · The Still Hand | 47 · O'Kane · Spirits (Alcohol) | Start: Ashford · T1 ★ | Bottom 10%".</summary>
        public static string RowLine(string characterId, bool selected)
        {
            return RowLine(CardOf(characterId), selected);
        }

        /// <summary>The seven card lines in display order (title, meta, start, standing, skill, boon, bond) + bio as the 8th.</summary>
        public static string[] CardLines(string characterId, bool selected)
        {
            return CardLines(CardOf(characterId), selected);
        }

        /// <summary>
        /// Compact multi-line row text for the select screen: title line ("&gt; Name · Role"),
        /// "age · family · scheme · Start: City · Tn ★ · StandingBand", the boon line, and the bio.
        /// </summary>
        public static string CardRowText(CharacterCard card, bool selected)
        {
            if (card == null || card.name.Length == 0) return "";
            string meta = MetaLine(card);
            string start = StartLine(card);
            string band = card.standingBand ?? "";
            string line2 = meta;
            if (start.Length > 0) line2 += (line2.Length > 0 ? " · " : "") + start;
            if (band.Length > 0) line2 += (line2.Length > 0 ? " · " : "") + band;
            string line3 = BoonLine(card);
            string line4 = card.bio ?? "";
            return TitleLine(card, selected) + "\n" + line2 + "\n" + line3 + "\n" + line4;
        }

        /// <summary>Card row text from a story-bible id.</summary>
        public static string CardRowText(string characterId, bool selected)
        {
            return CardRowText(CardOf(characterId), selected);
        }

        /// <summary>Full detail block for the selected character: the eight card lines joined with newlines.</summary>
        public static string DetailText(CharacterCard card)
        {
            string[] lines = CardLines(card, false);
            if (lines.Length == 0) return "";
            return string.Join("\n", lines);
        }

        /// <summary>Detail block from a story-bible id.</summary>
        public static string DetailText(string characterId)
        {
            return DetailText(CardOf(characterId));
        }

        // ------------------------------------------------------------------ selection / hints / errors

        /// <summary>"[Enter] Start as Cormac "Mac" Tulley · [Esc] Back" (no selection: "[Enter] Start · [Esc] Back").</summary>
        public static string Hint(string characterId)
        {
            return Hint(CardOf(characterId));
        }

        /// <summary>"[Enter] Start as &lt;name&gt; · [Esc] Back" from a card (empty card: "[Enter] Start · [Esc] Back").</summary>
        public static string Hint(CharacterCard card)
        {
            string name = card == null || !card.valid ? "" : card.name;
            return name.Length == 0 ? "[Enter] Start · [Esc] Back" : "[Enter] Start as " + name + " · [Esc] Back";
        }

        /// <summary>"Start as Cormac "Mac" Tulley" (the confirm button label); "" for unknown.</summary>
        public static string ConfirmLabel(string characterId)
        {
            return ConfirmLabel(CardOf(characterId));
        }

        /// <summary>"Start as &lt;name&gt;" from a card; "" for an empty card.</summary>
        public static string ConfirmLabel(CharacterCard card)
        {
            string name = card == null ? "" : card.name;
            return name.Length == 0 ? "" : "Start as " + name;
        }

        /// <summary>"&gt; " for the selected row, "" otherwise.</summary>
        public static string SelectionMarker(bool selected)
        {
            return selected ? "> " : "";
        }

        /// <summary>Standing tone from a card (Neutral for null/unknown).</summary>
        public static WarTone StandingToneOf(CharacterCard card)
        {
            return card == null ? WarTone.Neutral : StandingTone(card.standingId);
        }

        // ------------------------------------------------------------------ navigation helpers

        /// <summary>Wraps an index into 0..count-1; 0 when count &lt;= 0.</summary>
        public static int WrapIndex(int index, int count)
        {
            if (count <= 0) return 0;
            int m = index % count;
            return m < 0 ? m + count : m;
        }

        /// <summary>Moves `index` by `delta` inside 0..count-1 with wrap; 0 when count &lt;= 0.</summary>
        public static int StepIndex(int index, int delta, int count)
        {
            if (count <= 0) return 0;
            return WrapIndex(index + delta, count);
        }

        /// <summary>Clamps an index into 0..count-1 (-1 when count &lt;= 0).</summary>
        public static int ClampIndex(int index, int count)
        {
            if (count <= 0) return -1;
            if (index < 0) return 0;
            if (index >= count) return count - 1;
            return index;
        }

        /// <summary>Family id of the character at roster index ("" out of range).</summary>
        public static string FamilyOfRosterIndex(int rosterIndex)
        {
            if (rosterIndex < 0 || rosterIndex >= Entries.Length) return "";
            return Entries[rosterIndex].family;
        }

        /// <summary>Moves `rosterIndex` to the same slot in the next/previous family column (wraps across the 3 families; the slot clamps to the family size).</summary>
        public static int StepFamily(int rosterIndex, int delta)
        {
            int index = ClampIndex(rosterIndex, Entries.Length);
            if (index < 0) return 0;
            string family = Entries[index].family;
            int famIdx = FamilyIndex(family);
            if (famIdx < 0) return 0;
            int slot = index - FamilyStartIndex(family);
            int nextFam = WrapIndex(famIdx + delta, FamilyIds.Length);
            string nextFamily = FamilyIds[nextFam];
            int count = FamilyCount(nextFamily);
            if (count <= 0) return index;
            if (slot >= count) slot = count - 1;
            return FamilyStartIndex(nextFamily) + slot;
        }

        // ------------------------------------------------------------------ tone hints

        /// <summary>Standing band tone: bottom10 / lower muted, middle cream, upper amber, top10 green.</summary>
        public static WarTone StandingTone(string standingId)
        {
            switch (standingId == null ? "" : standingId.Trim().ToLowerInvariant())
            {
                case "bottom10": return WarTone.Muted;
                case "lower": return WarTone.Muted;
                case "middle": return WarTone.Cream;
                case "upper": return WarTone.Amber;
                case "top10": return WarTone.Green;
                default: return WarTone.Neutral;
            }
        }

        /// <summary>Tone of a character's standing band (Neutral for unknown).</summary>
        public static WarTone StandingToneOf(string characterId)
        {
            return StandingTone(StandingId(characterId));
        }

        // ------------------------------------------------------------------ compact runtime card + detail strip (CSEL restyle)

        /// <summary>Longest runtime card headline (name — role tag) before clipping with "…".</summary>
        public const int HeadlineMaxChars = 44;

        /// <summary>Family word for the runtime column header: "O'KANE" / "BEAUMONT" / "HALLORAN"; "" for unknown.</summary>
        public static string FamilyUpper(string familyId)
        {
            return FamilyName(familyId).ToUpperInvariant();
        }

        /// <summary>Runtime column sub-header: "7 playable · Spirits (Alcohol)" (count clamped &gt;= 0); "" for unknown.</summary>
        public static string FamilyCountLine(string familyId, int count)
        {
            if (FamilyName(familyId).Length == 0) return "";
            return (count < 0 ? 0 : count) + " playable · " + FamilyScheme(familyId);
        }

        /// <summary>Header-right counter chip: "20 playable · 3 houses" (singular "1 house"; 0 houses drops the houses clause).</summary>
        public static string CounterLine(int characters, int houses)
        {
            int n = characters < 0 ? 0 : characters;
            int h = houses < 0 ? 0 : houses;
            if (h == 0) return n + " playable";
            return n + " playable · " + h + (h == 1 ? " house" : " houses");
        }

        /// <summary>Runtime card line 1: "Cormac "Mac" Tulley — The Still Hand" (name — role tag), clipped to HeadlineMaxChars with "…".</summary>
        public static string CardHeadline(CharacterCard card)
        {
            if (card == null || card.name.Length == 0) return "";
            string role = (card.roleTag ?? "").Trim();
            string line = role.Length > 0 ? card.name + " — " + role : card.name;
            return CompactClip(line, HeadlineMaxChars);
        }

        /// <summary>Runtime card line 1 from a story-bible id.</summary>
        public static string CardHeadline(string characterId)
        {
            return CardHeadline(CardOf(characterId));
        }

        /// <summary>Runtime card line 2: "47 · Spirits (Alcohol) · Ashford · T1 ★" (age · scheme · start city · tier stars; empty parts skipped).</summary>
        public static string CardSubline(CharacterCard card)
        {
            if (card == null) return "";
            string line = "";
            if (card.age > 0) line += card.age.ToString();
            if (card.scheme.Length > 0) line += (line.Length > 0 ? " · " : "") + card.scheme;
            if (card.cityName.Length > 0) line += (line.Length > 0 ? " · " : "") + card.cityName;
            if (card.tier > 0) line += (line.Length > 0 ? " · " : "") + "T" + card.tier + " " + Stars(card.tier);
            return line;
        }

        /// <summary>Runtime card line 2 from a story-bible id.</summary>
        public static string CardSubline(string characterId)
        {
            return CardSubline(CardOf(characterId));
        }

        /// <summary>Runtime card text (what CSEL_Card RowText caches): headline + newline + subline; "" for an empty card.</summary>
        public static string CardCompactText(CharacterCard card)
        {
            string head = CardHeadline(card);
            if (head.Length == 0) return "";
            string sub = CardSubline(card);
            return sub.Length > 0 ? head + "\n" + sub : head;
        }

        /// <summary>Runtime card text from a story-bible id.</summary>
        public static string CardCompactText(string characterId)
        {
            return CardCompactText(CardOf(characterId));
        }

        /// <summary>Medallion initials (2 letters): first letters of the first and last non-nickname word ("Cormac "Mac" Tulley" → "CT"); one word → its first two letters; none → "".</summary>
        public static string DetailInitials(CharacterCard card)
        {
            return card == null ? "" : Initials(card.name);
        }

        /// <summary>Medallion initials from a story-bible id.</summary>
        public static string DetailInitials(string characterId)
        {
            return DetailInitials(CardOf(characterId));
        }

        private static string Initials(string name)
        {
            string text = (name ?? "").Trim();
            if (text.Length == 0) return "";
            string[] parts = text.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            string first = "", last = "";
            for (int i = 0; i < parts.Length; i++)
            {
                string word = parts[i];
                if (word.Length == 0) continue;
                if (word[0] == '"' || word[0] == '\'') continue;   // nicknames like "Mac"
                if (!char.IsLetter(word[0])) continue;
                if (first.Length == 0) first = word;
                last = word;
            }
            if (first.Length == 0) return "";
            if (last != first) return char.ToUpperInvariant(first[0]).ToString() + char.ToUpperInvariant(last[0]);
            if (first.Length >= 2) return char.ToUpperInvariant(first[0]).ToString() + char.ToUpperInvariant(first[1]);
            return char.ToUpperInvariant(first[0]).ToString();
        }

        /// <summary>Detail strip line: "Family: O'Kane · Standing: Top 10%" (empty parts dropped).</summary>
        public static string DetailFamilyStanding(CharacterCard card)
        {
            if (card == null) return "";
            string line = "";
            if (card.familyName.Length > 0) line += "Family: " + card.familyName;
            if (card.standingBand.Length > 0) line += (line.Length > 0 ? " · " : "") + "Standing: " + card.standingBand;
            return line;
        }

        /// <summary>Detail strip family/standing line from a story-bible id.</summary>
        public static string DetailFamilyStanding(string characterId)
        {
            return DetailFamilyStanding(CardOf(characterId));
        }

        /// <summary>Detail strip bond line: "Bond: Bridie O'Kane · Ashford · playable cross-link" (city omitted when empty; the bond note stays in BondLine).</summary>
        public static string DetailBondLine(CharacterCard card)
        {
            if (card == null || card.bondName.Length == 0) return "";
            string kind = card.bondPlayable ? "playable cross-link" : "NPC";
            string city = card.bondCityName ?? "";
            return "Bond: " + card.bondName + (city.Length > 0 ? " · " + city : "") + " · " + kind;
        }

        /// <summary>Detail strip bond line from a story-bible id.</summary>
        public static string DetailBondLine(string characterId)
        {
            return DetailBondLine(CardOf(characterId));
        }

        /// <summary>Detail strip bio: "Bio: &lt;bio&gt;" ("" when the bio is empty).</summary>
        public static string DetailBioLine(CharacterCard card)
        {
            if (card == null || card.bio.Length == 0) return "";
            return "Bio: " + card.bio;
        }

        /// <summary>Detail strip bio from a story-bible id.</summary>
        public static string DetailBioLine(string characterId)
        {
            return DetailBioLine(CardOf(characterId));
        }

        private static string CompactClip(string text, int max)
        {
            string s = text ?? "";
            if (max <= 0) return "";
            if (s.Length <= max) return s;
            if (max == 1) return "\u2026";
            return s.Substring(0, max - 1) + "\u2026";
        }

        /// <summary>Family accent tone: O'Kane amber, Beaumont green, Halloran cream.</summary>
        public static WarTone FamilyTone(string familyId)
        {
            switch (familyId == null ? "" : familyId.Trim().ToLowerInvariant())
            {
                case "okane": return WarTone.Amber;
                case "beaumont": return WarTone.Green;
                case "halloran": return WarTone.Cream;
                default: return WarTone.Neutral;
            }
        }

        // ------------------------------------------------------------------ full-screen lineup stage copy (visual overhaul, additive)

        /// <summary>Kicker above the start-city card.</summary>
        public const string StartCityKicker = "START CITY";
        /// <summary>Hint under the hero stage.</summary>
        public const string RotateHint = "drag \u21bb rotate";
        /// <summary>Ghost Back button label of the full-screen layout.</summary>
        public const string BackButtonLabel = "\u25c0 BACK [Esc]";
        /// <summary>Prefix of the primary CTA label ("\u25b6 START AS DARLENE").</summary>
        public const string CtaPrefix = "\u25b6 ";
        /// <summary>Marker of the selected roster card.</summary>
        public const string SelectedMarker = "\u25b6";

        /// <summary>Dossier micro-row labels (uppercase, never colour-only state).</summary>
        public static class DossierLabels
        {
            public const string Skill = "SKILL";
            public const string Boon = "BOON";
            public const string Bond = "BOND";
            public const string Bio = "BIO";
            public const string Standing = "STANDING";
            public const string StartCity = "START CITY";
            public const string Family = "FAMILY";
        }

        /// <summary>One-line family motto for the family card; "" for unknown.</summary>
        public static string FamilyMotto(string familyId)
        {
            switch (familyId == null ? "" : familyId.Trim().ToLowerInvariant())
            {
                case "okane": return "Blood remembers what the bottle forgets.";
                case "beaumont": return "The house always keeps its share.";
                case "halloran": return "What the mountain grows, the mountain keeps.";
                default: return "";
            }
        }

        /// <summary>Family crest tab sub-line: "7 \u00b7 Spirits (Alcohol)" (count clamped &gt;= 0); "" for unknown.</summary>
        public static string FamilyTabLine(string familyId, int count)
        {
            string scheme = FamilyScheme(familyId);
            if (scheme.Length == 0) return "";
            return (count < 0 ? 0 : count) + " \u00b7 " + scheme;
        }

        /// <summary>Family card scheme caption from the existing scheme copy: "Spirits \u2014 Alcohol", "Gambling", "Botanicals \u2014 Bud"; "" for unknown.</summary>
        public static string FamilySchemeCaption(string familyId)
        {
            string scheme = FamilyScheme(familyId);
            if (scheme.Length == 0) return "";
            int open = scheme.IndexOf('(');
            int close = scheme.LastIndexOf(')');
            if (open > 0 && close > open)
                return scheme.Substring(0, open).Trim() + " \u2014 " + scheme.Substring(open + 1, close - open - 1).Trim();
            return scheme;
        }

        /// <summary>Header/tab counter chip: "20/20" (both clamped &gt;= 0).</summary>
        public static string CounterChip(int count, int total)
        {
            return (count < 0 ? 0 : count) + "/" + (total < 0 ? 0 : total);
        }

        /// <summary>
        /// Standing pips filled 0..5 from a band word ("Bottom 10%" -> 1, "Lower" -> 2, "Middle" -> 3,
        /// "Upper" -> 4, "Top 10%" -> 5) or a band id ("bottom10" -> 1 ... "top10" -> 5); 0 when unknown.
        /// </summary>
        public static int StandingPipCount(string band)
        {
            switch ((band ?? "").Trim().ToLowerInvariant())
            {
                case "bottom 10%": case "bottom10": return 1;
                case "lower": return 2;
                case "middle": return 3;
                case "upper": return 4;
                case "top 10%": case "top10": return 5;
                default: return 0;
            }
        }

        /// <summary>Accessible standing pip glyphs: 5 glyphs, `filled` (clamped 0..5) "\u25ae" then "\u25af"; "" when filled &lt;= 0.</summary>
        public static string StandingPipText(int filled)
        {
            int n = filled < 0 ? 0 : (filled > 5 ? 5 : filled);
            if (n == 0) return "";
            string s = "";
            for (int i = 0; i < 5; i++) s += i < n ? "\u25ae" : "\u25af";
            return s;
        }

        /// <summary>Primary CTA label: "START AS DARLENE" (name upper-cased, trimmed); "" for an empty name.</summary>
        public static string CtaLabel(string name)
        {
            string n = (name ?? "").Trim();
            return n.Length == 0 ? "" : "START AS " + n.ToUpperInvariant();
        }

        /// <summary>Full CTA button caption: "\u25b6 START AS DARLENE"; "" for an empty name.</summary>
        public static string CtaButtonLabel(string name)
        {
            string label = CtaLabel(name);
            return label.Length == 0 ? "" : CtaPrefix + label;
        }

        /// <summary>Start-city card headline: "ASHFORD \u00b7 TIER 2"; "" when the card has no city and no tier.</summary>
        public static string StartCityCardLine(CharacterCard card)
        {
            if (card == null) return "";
            string city = (card.cityName ?? "").Trim();
            string line = city.ToUpperInvariant();
            if (card.tier > 0) line += (line.Length > 0 ? " \u00b7 " : "") + "TIER " + card.tier;
            return line;
        }

        /// <summary>Start-city card tier sub-line: "T2 \u2605\u2605" ("" when tier &lt;= 0 / null card).</summary>
        public static string StartCityTierStars(CharacterCard card)
        {
            if (card == null || card.tier <= 0) return "";
            return "T" + card.tier + " " + Stars(card.tier);
        }

        /// <summary>
        /// Deterministic 0..8 cell of the 3x3 start-district dot grid for a city name + tier
        /// (0 when both are empty / non-positive, else always 0..8). Pure hash, no state.
        /// </summary>
        public static int StartCityCell(string cityName, int tier)
        {
            string s = (cityName ?? "").Trim().ToLowerInvariant();
            if (s.Length == 0 && tier <= 0) return 0;
            int sum = 0;
            for (int i = 0; i < s.Length; i++) sum = (sum * 31 + s[i]) % 9;
            sum = (sum + (tier > 0 ? tier * 3 : 0) + 9) % 9;
            return sum;
        }

        /// <summary>Dossier SKILL value: the card's skill text ("" for null).</summary>
        public static string DossierSkill(CharacterCard card)
        {
            return card == null ? "" : (card.skill ?? "");
        }

        /// <summary>Dossier BOON value: "Still Hand \u2014 the sweet-spot window ..." (name \u2014 description; empty parts dropped).</summary>
        public static string DossierBoon(CharacterCard card)
        {
            if (card == null) return "";
            string name = (card.boonName ?? "").Trim();
            string desc = (card.boonDesc ?? "").Trim();
            if (name.Length == 0) return desc;
            return desc.Length == 0 ? name : name + " \u2014 " + desc;
        }

        /// <summary>Dossier BOND value: "Bridie O'Kane \u00b7 Ashford \u00b7 playable cross-link" (city dropped when empty).</summary>
        public static string DossierBond(CharacterCard card)
        {
            if (card == null || card.bondName.Length == 0) return "";
            string city = (card.bondCityName ?? "").Trim();
            string line = card.bondName + (city.Length > 0 ? " \u00b7 " + city : "");
            return line + (card.bondPlayable ? " \u00b7 playable cross-link" : " \u00b7 NPC");
        }

        /// <summary>Dossier STANDING value: "Bottom 10% \u2014 released last week ..." (band word first, never colour-only).</summary>
        public static string DossierStanding(CharacterCard card)
        {
            if (card == null || card.standingBand.Length == 0) return "";
            string note = (card.standingLine ?? "").Trim();
            return note.Length == 0 ? card.standingBand : card.standingBand + " \u2014 " + note;
        }

        /// <summary>Dossier BIO value: the card's bio ("" for null).</summary>
        public static string DossierBio(CharacterCard card)
        {
            return card == null ? "" : (card.bio ?? "");
        }
    }
}
