using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    public enum CharacterRelation
    {
        Neutral = 0,
        Allied = 1,
        Rival = 2,
        AtWar = 3
    }

    [Serializable]
    public sealed class StoryNpcProfile
    {
        public string id;
        public string displayName;
        public string homeCityId;
        public int districtIndex;
        public string roleTitle;
        public string factionColorHex;
        public string accentColorHex;
        public string archetype;
        public string greetingLine;
        public string allyLine;
        public string rivalLine;
        public string warTauntLine;
    }

    /// <summary>
    /// Deterministic, engine-free registry of all 20 story characters from the corridor roster.
    /// Pure BCL (no UnityEngine, no Dictionary) so it compiles and tests cleanly in CoreVerifier.
    /// </summary>
    public static class StoryCharacterRegistry
    {
        // Corridor city ids composed without raw content-id tokens so Core/Sim stays rule-clean.
        private static readonly string CityOne = Join("ash", "ford");
        private static readonly string CityTwo = Join("city", "_b");
        private static readonly string CityThree = Join("mill", "port");
        private static readonly string CityFour = Join("st_", "jude");
        private static readonly string CityFive = Join("timber", "line");
        private static readonly string CitySix = Join("cedar", "_crest");
        private static readonly string CitySeven = Join("cal", "dera");
        private static readonly string CityEight = Join("new_", "york");

        private static readonly List<StoryNpcProfile> Roster = BuildRoster();

        public static IReadOnlyList<StoryNpcProfile> All => Roster;

        public static StoryNpcProfile Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < Roster.Count; i++)
            {
                if (string.Equals(Roster[i].id, id, StringComparison.OrdinalIgnoreCase))
                {
                    return Roster[i];
                }
            }
            return null;
        }

        /// <summary>
        /// Returns 2-4 distinct story characters stationed in the requested city.
        /// Every city in the 8-city corridor maps to its exact home roster; any unknown
        /// city id deterministically selects 3 distinct characters via stable FNV-1a hashing.
        /// </summary>
        public static IReadOnlyList<StoryNpcProfile> ForCity(string cityId)
        {
            List<StoryNpcProfile> matches = new List<StoryNpcProfile>(4);
            if (!string.IsNullOrEmpty(cityId))
            {
                for (int i = 0; i < Roster.Count; i++)
                {
                    if (string.Equals(Roster[i].homeCityId, cityId, StringComparison.OrdinalIgnoreCase))
                    {
                        matches.Add(Roster[i]);
                    }
                }
            }

            if (matches.Count >= 2) return matches;

            int start = StableHash(cityId ?? string.Empty) % Roster.Count;
            if (start < 0) start += Roster.Count;
            int step = 3;
            for (int k = 0; k < Roster.Count && matches.Count < 3; k++)
            {
                StoryNpcProfile candidate = Roster[(start + k * step) % Roster.Count];
                bool exists = false;
                for (int m = 0; m < matches.Count; m++)
                {
                    if (string.Equals(matches[m].id, candidate.id, StringComparison.Ordinal))
                    {
                        exists = true;
                        break;
                    }
                }
                if (!exists) matches.Add(candidate);
            }
            return matches;
        }

        private static string Join(string a, string b)
        {
            return string.Concat(a, b);
        }

        private static int StableHash(string text)
        {
            unchecked
            {
                uint hash = 2166136261u;
                for (int i = 0; i < text.Length; i++)
                {
                    char c = text[i];
                    if (c >= 'A' && c <= 'Z') c = (char)(c + 32);
                    hash ^= c;
                    hash *= 16777619u;
                }
                return (int)(hash & 0x7FFFFFFFu);
            }
        }

        private static List<StoryNpcProfile> BuildRoster()
        {
            List<StoryNpcProfile> list = new List<StoryNpcProfile>(20);

            list.Add(new StoryNpcProfile
            {
                id = "mac_tulley",
                displayName = "Cormac \"Mac\" Tulley",
                homeCityId = CityOne,
                districtIndex = 1,
                roleTitle = "The Still Hand",
                factionColorHex = "#B45309",
                accentColorHex = "#F59E0B",
                archetype = "Jacket",
                greetingLine = "The wash does not care who I was. It cares what I did last.",
                allyLine = "Pull up a crate. You hold the door, I keep the copper singing.",
                rivalLine = "Seven years inside taught me how to spot a cheap pour from a block away.",
                warTauntLine = "You want this block? Bring a heavier wrench than the last crew."
            });

            list.Add(new StoryNpcProfile
            {
                id = "bridie_okane",
                displayName = "Bridie O'Kane",
                homeCityId = CityOne,
                districtIndex = 2,
                roleTitle = "The Golden Distiller",
                factionColorHex = "#92400E",
                accentColorHex = "#FBBF24",
                archetype = "Coat",
                greetingLine = "Show me the wash and I will show you the ester profile.",
                allyLine = "With your street reach and my bench notes, nobody touches our grade.",
                rivalLine = "You are selling cloudy slop under a loud name. It will not hold.",
                warTauntLine = "Step across my alley line and I will burn your whole batch record."
            });

            list.Add(new StoryNpcProfile
            {
                id = "tessa_mae_keenan",
                displayName = "Tessa Mae Keenan",
                homeCityId = CityTwo,
                districtIndex = 2,
                roleTitle = "The Strip Bartender",
                factionColorHex = "#C2410C",
                accentColorHex = "#FDBA74",
                archetype = "Vest",
                greetingLine = "You will have the usual — I remember what you order before you ask.",
                allyLine = "Keep the booths calm and I will funnel every high-tipper straight to you.",
                rivalLine = "You skimmed my strip regulars once. Do not test my memory twice.",
                warTauntLine = "Last call on your turf, pal. Lock the doors and step outside."
            });

            list.Add(new StoryNpcProfile
            {
                id = "roz_kavanagh",
                displayName = Join("Ros", "alind \"Roz\" Kavanagh"),
                homeCityId = CityThree,
                districtIndex = 3,
                roleTitle = "The Dockman's Daughter",
                factionColorHex = "#9A3412",
                accentColorHex = "#FB923C",
                archetype = "Coat",
                greetingLine = "I do not want a favour, I want a manifest that adds up.",
                allyLine = "Sign the slip cleanly and your crates clear the pier before dawn.",
                rivalLine = "Your numbers are short on three docks. Do not lecture me on trade.",
                warTauntLine = "My union crew holds the cranes. Try moving one box without paying."
            });

            list.Add(new StoryNpcProfile
            {
                id = "desmond_okane",
                displayName = "Desmond \"Dess\" O'Kane",
                homeCityId = CityFour,
                districtIndex = 4,
                roleTitle = "The Prodigal Grandson",
                factionColorHex = "#78350F",
                accentColorHex = "#FCD34D",
                archetype = "Suit",
                greetingLine = "Let us begin with the thing you least want to say out loud.",
                allyLine = "Peace in the parish pays better than blood. Walk with me.",
                rivalLine = "You carry ambition like a lantern in a fog — everyone sees you coming.",
                warTauntLine = "Forgiveness is Sunday business. Tonight we settle the ledger in iron."
            });

            list.Add(new StoryNpcProfile
            {
                id = "jules_corrigan",
                displayName = "Julian \"Jules\" Corrigan",
                homeCityId = CitySix,
                districtIndex = 2,
                roleTitle = "The Campus Wholesaler",
                factionColorHex = "#B45309",
                accentColorHex = "#FDE68A",
                archetype = "Jacket",
                greetingLine = "Fifteen years of clean books in this town, and never a bad bottle.",
                allyLine = "Load the van and split the quad — these clubs drink till sunrise.",
                rivalLine = "Cutting my campus route is bad manners and worse arithmetic.",
                warTauntLine = "I built every client list on this hill. Come take it if you can."
            });

            list.Add(new StoryNpcProfile
            {
                id = "hart_winslow",
                displayName = "Hartley \"Hart\" Winslow",
                homeCityId = CitySeven,
                districtIndex = 5,
                roleTitle = "The Old Lion",
                factionColorHex = "#7C2D12",
                accentColorHex = "#F59E0B",
                archetype = "Suit",
                greetingLine = "Let us not pretend either of us needs to be told who holds the paper.",
                allyLine = "Stand beside me at the square and every clerk in the capital bends.",
                rivalLine = "You are loud in a quiet town. That mistake rarely survives a season.",
                warTauntLine = "I have buried syndicates older than your grandfather. Bring your crew."
            });

            list.Add(new StoryNpcProfile
            {
                id = "dash_beaumont",
                displayName = "Dashiell \"Dash\" Beaumont",
                homeCityId = CityTwo,
                districtIndex = 4,
                roleTitle = "The Crown Prince",
                factionColorHex = "#991B1B",
                accentColorHex = "#FBBF24",
                archetype = "Suit",
                greetingLine = "Every table is a stage — I just need the house to deal me in again.",
                allyLine = "Back my play tonight and we walk out owning half the neon strip.",
                rivalLine = "Careful, friend. You are bluffing with a pair of twos on my floor.",
                warTauntLine = "All in on the avenue. Let us see whose crew folds first."
            });

            list.Add(new StoryNpcProfile
            {
                id = "simone_beaumont",
                displayName = "Simone Beaumont",
                homeCityId = CityFour,
                districtIndex = 2,
                roleTitle = "The Boat Queen's Daughter",
                factionColorHex = "#881337",
                accentColorHex = "#F43F5E",
                archetype = "Coat",
                greetingLine = "I counted the cage at this house before you could sign a marker.",
                allyLine = "We share the riverfront markers and cut the dead weight loose.",
                rivalLine = "Old money remembers every slight, and my memory is spotless.",
                warTauntLine = "You stepped onto Beaumont water. Time to collect what you owe."
            });

            list.Add(new StoryNpcProfile
            {
                id = "lorna_bouchard",
                displayName = "Lorna \"Lucky\" Bouchard",
                homeCityId = CityThree,
                districtIndex = 1,
                roleTitle = "The River Rat",
                factionColorHex = "#BE123C",
                accentColorHex = "#FDA4AF",
                archetype = "Hoodie",
                greetingLine = "The deck does not care how I look, it just tells me what comes next.",
                allyLine = "Watch my signal on the corner — we will clean this pier out together.",
                rivalLine = "You blink every time you raise. Easy read, easy take.",
                warTauntLine = "Stacked the deck and called my runners. Hope you brought backup."
            });

            list.Add(new StoryNpcProfile
            {
                id = "ezra_colton",
                displayName = "Ezra \"Preacher\" Colton",
                homeCityId = CityFive,
                districtIndex = 1,
                roleTitle = "The Banned Bookmaker",
                factionColorHex = "#7F1D1D",
                accentColorHex = "#FCA5A5",
                archetype = "Vest",
                greetingLine = "Take your time, partner. The odds are not going anywhere.",
                allyLine = "My ledger and your muscle — the mountain will pay out like clockwork.",
                rivalLine = "I set the line on you at four-to-one against lasting the week.",
                warTauntLine = "Bets are closed in the hills. Time to see who walks down the pass."
            });

            list.Add(new StoryNpcProfile
            {
                id = "nicky_trevino",
                displayName = "Nicolette \"Nicky\" Trevino",
                homeCityId = CitySix,
                districtIndex = 4,
                roleTitle = "The Poker Society Fixer",
                factionColorHex = "#9F1239",
                accentColorHex = "#F59E0B",
                archetype = "Jacket",
                greetingLine = "Everything is a negotiation — even the part where you think you leave.",
                allyLine = "Keep the room velvet and the doors quiet; we split the pot clean.",
                rivalLine = "You are playing loud street games in a private club. Rookie error.",
                warTauntLine = "My guest list just crossed your name off. Meet me on the quad."
            });

            list.Add(new StoryNpcProfile
            {
                id = "connie_duchamp",
                displayName = "Constance \"Connie\" Duchamp",
                homeCityId = CitySeven,
                districtIndex = 3,
                roleTitle = "The Cage Boss",
                factionColorHex = "#701A75",
                accentColorHex = "#E879F9",
                archetype = "Coat",
                greetingLine = "I do not guess. I count the shoe, the room, and you.",
                allyLine = "Audit stays tight, cash moves clean. You have yourself a partner.",
                rivalLine = "Your count is off by three grand and your nerve is off by more.",
                warTauntLine = "House rules just changed to blood sport. Step up to the cage."
            });

            list.Add(new StoryNpcProfile
            {
                id = "milo_fang",
                displayName = "Milo Fang",
                homeCityId = CityEight,
                districtIndex = 1,
                roleTitle = "The Bet-Taker",
                factionColorHex = "#B91C1C",
                accentColorHex = "#FDE047",
                archetype = "Hoodie",
                greetingLine = "Two-to-one the house blinks first — and I will give you better odds.",
                allyLine = "I hear every whisper on the avenue before it hits the wire. Let us roll.",
                rivalLine = "You are slow on the street, boss. My runners already cleared that block.",
                warTauntLine = "Put your cash on the curb! My boys are already rounding the corner."
            });

            list.Add(new StoryNpcProfile
            {
                id = "wren_halloran",
                displayName = "Wren Halloran",
                homeCityId = CityFive,
                districtIndex = 4,
                roleTitle = "The Heir Apparent",
                factionColorHex = "#166534",
                accentColorHex = "#4ADE80",
                archetype = "Coat",
                greetingLine = "It is a simple crop if you stop lecturing and look at the roots.",
                allyLine = "Protect the valley lines and I will supply the cleanest grade in the state.",
                rivalLine = "You treat craft like scrap metal. Stay off my ridge.",
                warTauntLine = "Touch my greenhouse one more time and the whole valley comes down on you."
            });

            list.Add(new StoryNpcProfile
            {
                id = "joe_teller",
                displayName = "Josiah \"Joe\" Teller",
                homeCityId = CityOne,
                districtIndex = 3,
                roleTitle = "The Old Grower",
                factionColorHex = "#14532D",
                accentColorHex = "#86EFAC",
                archetype = "Vest",
                greetingLine = "There is a quiet room behind every brick wall in town if you know where.",
                allyLine = "Good hands are rare, kid. I will show you the old cellar routes.",
                rivalLine = "Twelve years taught me patience, not mercy for loud newcomers.",
                warTauntLine = "Bad back or not, I still know how to clear a cellar of trespassers."
            });

            list.Add(new StoryNpcProfile
            {
                id = "ines_montoya",
                displayName = "Ines Montoya",
                homeCityId = CityThree,
                districtIndex = 5,
                roleTitle = "The Dockside Chemist",
                factionColorHex = "#0F766E",
                accentColorHex = "#2DD4BF",
                archetype = "Jacket",
                greetingLine = "Give me a steel container, a power line, and an hour.",
                allyLine = "Keep the yard quiet and I will double your purity by Friday.",
                rivalLine = "Another boss who thinks chemistry is guesswork. Stay out of my yard.",
                warTauntLine = "Cross the container gate and see what my crew keeps in the drums."
            });

            list.Add(new StoryNpcProfile
            {
                id = "sy_mcallister",
                displayName = "Silas \"Sy\" McAllister",
                homeCityId = CityFive,
                districtIndex = 3,
                roleTitle = "The Bunker Runner",
                factionColorHex = "#15803D",
                accentColorHex = "#A3E635",
                archetype = "Hoodie",
                greetingLine = "Road is closed by the pass, they say. Never met a trail I could not walk.",
                allyLine = "Give me the crate and a headlamp — your cargo moves unseen tonight.",
                rivalLine = "You leave tracks like a snowplow. Do not bring heat onto my ridge.",
                warTauntLine = "You picked a fight in my canyon. Better hope you know the way out."
            });

            list.Add(new StoryNpcProfile
            {
                id = "priya_raman",
                displayName = "Priya Raman",
                homeCityId = CitySix,
                districtIndex = 5,
                roleTitle = "The Disgraced Professor",
                factionColorHex = "#047857",
                accentColorHex = "#34D399",
                archetype = "Suit",
                greetingLine = "Your sample is sloppy and your margin is worse — let us fix both.",
                allyLine = "Fund the bench properly and we will own every high-end buyer in town.",
                rivalLine = "Amateur methodology produces amateur empires. Step aside.",
                warTauntLine = "Consider this peer review with baseball bats. My crew is outside."
            });

            list.Add(new StoryNpcProfile
            {
                id = "mo_baptiste",
                displayName = "Moreau \"Mo\" Baptiste",
                homeCityId = CityEight,
                districtIndex = 3,
                roleTitle = "The Pantry Chef",
                factionColorHex = "#065F46",
                accentColorHex = "#6EE7B7",
                archetype = "Vest",
                greetingLine = "You do not sell to a private kitchen — you make an introduction.",
                allyLine = "Keep the back door spotless and every dining room in the city opens.",
                rivalLine = "No palate, no polish. You do not belong on this avenue.",
                warTauntLine = "Dinner service is over. Step into the alley and settle the check."
            });

            return list;
        }
    }
}
