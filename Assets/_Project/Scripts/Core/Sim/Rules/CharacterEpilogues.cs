using System;

namespace Underlord.Core
{
    /// <summary>
    /// Phase 3 (v13) — per-character epilogues for the ending cards: one 1-2 sentence line for
    /// each of the 20 playable mains x the 4 endings (80 strings, all &lt;= 220 chars), in the
    /// voice of docs/narrative (story-bible §5, finale-the-reading.md §8-§9).
    ///
    /// CharacterEpilogues.Epilogue(endingId, characterId): the character's line for that ending;
    /// falls back to the generic ending epilogue (Generic) for a legacy run ("" / unknown
    /// character id) or an unknown ending id. EndingRules.Epilogue(...) and
    /// GameManager.EndingEpilogue wrap this; EndingUI can show the fixed epilogue plus the
    /// character line underneath.
    /// </summary>
    public static class CharacterEpilogues
    {
        public const string EndingUntouchable = RunOutcomes.EndingUntouchable;
        public const string EndingKingpin = RunOutcomes.EndingKingpin;
        public const string EndingFall = RunOutcomes.EndingFall;
        public const string EndingGhost = RunOutcomes.EndingGhost;

        /// <summary>Fixed epilogue per ending (shown for legacy runs / unknown characters).</summary>
        public const string GenericIronDon = "You walked out of the courthouse past reporters you own. Back home they tell it like it started with an RV. You never corrected them.";
        public const string GenericKingpin = "The warehouses say 'logistics.' The stationery says 'Family Trust.' You're seen in a clean suit, and nobody remembers the other trousers.";
        public const string GenericFall = "The case file closes at 18 of 20. The Heartland still smells like smoke. You made the front page \u2014 and the cell block.";
        public const string GenericGhost = "The car was a rental. The name on the passport is new. Somewhere in another time zone, a man gets on a bus and doesn't look back.";

        // [0] characterId, [1] ending_untouchable (Iron Don), [2] ending_kingpin (Legitimate
        // Tycoon), [3] ending_fall (King of Ashes), [4] ending_ghost (The Ghost).
        private static readonly string[][] Table =
        {
            new[] { "mac_tulley",
                "Mac Tulley takes the chair his mother's copper pot was waiting for, and Bridie runs the old O'Kane wash under the new banner. The Still Hand finally signs his own name.",
                "Mac burns the Charter with a distiller's steady hand; the O'Kane wash goes legal under Bridie's label, and he never touches the other trousers again.",
                "The Still Hand goes down with the wash: the case file reads 18 of 20 and Mac's name is on the first page. Bridie keeps the copper pot.",
                "Mac hands Bridie the copper pot and the keys and takes the bus out. Somewhere south, a still hand opens a bar with no sign." },
            new[] { "bridie_okane",
                "Bridie O'Kane takes the chair with Griff behind her and the golden wash at her back. The corridor drinks her label and never asks who signed.",
                "Bridie files the incorporation papers herself; the O'Kane still becomes a licensed distillery and Griff keeps the books honest.",
                "The Golden Distiller makes the front page and the cell block; the wash still runs at the Spur, but nobody drinks to her name.",
                "Bridie pours one last round, hands Griff the still, and is gone before the bus pulls out. No forwarding address on the label." },
            new[] { "tessa_mae_keenan",
                "Tessa Mae takes the chair with her mother's matchbook in her pocket; the whole Strip pours the toast.",
                "Tessa retires a licensed hotelier; the Strip's books balance, and the matchbook stays framed behind the bar.",
                "Tessa goes down with the Strip's long ledger; the case file names her, and the bar stays dark.",
                "Tessa walks out between last call and sunrise; somewhere, a bar has a bartender nobody recognises." },
            new[] { "roz_kavanagh",
                "Roz sets the chair under Hattie's coat and pays every widow the corridor forgot; the dockman's daughter signs the pledge.",
                "Roz turns the pension carbons over to the lawyers; the corridor's widows get their first honest cheque.",
                "The dockman's daughter takes the fall the corridor promised nobody; the carbon copies go with her.",
                "Roz leaves the coat lining behind and catches the morning bus; the harbour keeps her name and nothing else." },
            new[] { "desmond_okane",
                "Desmond takes the chair for both his name and Simone's; the two houses stop keeping score.",
                "Desmond and Simone sign the papers side by side; a licensed distillery and a licensed gaming company share one honest book.",
                "Desmond falls with the house; Simone is left reading the Charter to an empty room.",
                "Desmond walks out one door and Simone out the other; nobody can say which of them is coming back." },
            new[] { "jules_corrigan",
                "Jules takes the chair and Gwen reopens her bookstore on the same block; the arithmetic finally favours him.",
                "Jules retires to the wholesale licence he always wanted; Gwen's bookshop sells the ledger to a museum.",
                "The campus wholesaler falls with the ledger that held the freeze; Gwen keeps his books in the back room.",
                "Jules leaves a note for Gwen and the warehouses to the lawyers; the wholesaler with no address." },
            new[] { "hart_winslow",
                "Hart Winslow climbs back to the chair the old lion lost, Lavinia's exhibit in hand; the statehouse does as it is told.",
                "Hart makes the 9 October audit public and retires a vindicated lawyer; Lavinia argues the appeal for the last time.",
                "The old lion goes down in the same case file that broke him; his fall is burned into two pages and a cell block.",
                "Hart signs Exhibit 14 over to Lavinia and lets the bus carry him; the lion with a new name and an old limp." },
            new[] { "dash_beaumont",
                "Dash takes the chair of his mother's corridor; Connie's cage slips are the first paper read into the minutes.",
                "Dash files the Beaumont gaming company papers himself; Connie's count closes the same afternoon.",
                "The Crown Prince falls with the house's arithmetic; Connie's slips name every hand in the ledger.",
                "Dash hands the ledger to Connie and goes south; the Strip remembers a Prince who never came back." },
            new[] { "simone_beaumont",
                "Simone takes the chair with Desmond at her shoulder; the boat and the still answer one bell.",
                "Simone buys the gaming licence clean; Desmond never looked so un-sued.",
                "Simone reads the Charter aloud to a room that will not sit for her; the case file closes her house.",
                "Simone lets the bus take her from her own verdict; the boat keeps a light for her." },
            new[] { "lorna_bouchard",
                "Lorna takes the chair with the riverboat's licence in her pocket; the water remembers who it owes.",
                "Lorna runs the river as a licensed freight lane; Et's barge lists the bill of sale where it can be read.",
                "The river rat makes the front page; the riverboat licence is exhibit nine and the river keeps running.",
                "Lorna slips out on the flood tide; the bus takes the river rat to another river." },
            new[] { "ezra_colton",
                "Ezra takes the chair with Ruthie's ledger in his coat; the mountain finds a bookmaker who finally pays out.",
                "Preacher runs a licensed sportsbook out of the mountain; the old bookmaker's law gets rewritten honest.",
                "The bookmaker who called the fall gets called by the case file; the odds close at 18 of 20.",
                "Ezra closes the book and takes the bus; a preacher with no sermon leaves the odds to the mountain." },
            new[] { "nicky_trevino",
                "Nicky takes the chair and the Poker Society finally calls her the house; Beck deals the first honest hand.",
                "Nicky incorporates the society and walks away with a licence and a clean set of books.",
                "The fixer's own fix comes up short; Beck keeps her seat at the poker society and her silence.",
                "Nicky folds a winning hand on purpose and leaves the table; no one can read her ace." },
            new[] { "connie_duchamp",
                "Connie takes the chair of the house she counted shut; the cage slips are read into the minutes by her own hand.",
                "Connie turns the cage into a licensed counting house; Sylvie keeps the slips in a frame.",
                "The Cage Boss is the front page and the first count; the slips, the cage and the marker go into the case file.",
                "Connie pays her marker and takes the bus; the cage keeps one light on and nobody says for whom." },
            new[] { "milo_fang",
                "Milo takes the chair with Romy's ledger open beside the minutes; the A.K. page finally finds its place.",
                "Milo writes the last honest line in the ledger and takes his retirement where the sun is.",
                "The bet-taker loses the only bet he ever made on paper; Romy's ledger is exhibit one.",
                "Milo leaves Romy the ledger and leaves New York on the first bus; the odds go quiet." },
            new[] { "wren_halloran",
                "Wren takes the chair the mountain agrees to; the Halloran strain is named Halloran again.",
                "Wren runs the botanical company from the bunker glasshouse; Maeve gets her kitchen and her quiet.",
                "The heir apparent goes down with the ledger that never lied; the bunker doors shut behind her.",
                "Wren keeps the mountain green and her name out of the minutes; Tansy keeps the ledger and the secret." },
            new[] { "joe_teller",
                "Joe takes the chair at seventy-one with the Halloran seed ledger in his hand; the grow rooms answer to him.",
                "Joe puts down the hoe and signs the licence; the mountain's green goes legal with his thumbprint on it.",
                "The old grower goes down at the field he knew best; Abel carries the seed ledger home.",
                "Joe walks out of the old town with a pocket of seeds; the grow rooms keep his rows and forget his name." },
            new[] { "ines_montoya",
                "Ines takes the chair with a chemist's precision: the mountain's green is hers to keep and hers to name.",
                "Ines runs the licensed botanical lab on the docks; Trix keeps the counter and the books.",
                "The dockside chemist's notebooks become the case file's favourite exhibit; the lab goes cold.",
                "Ines leaves Trix the still and takes the tide; the docks remember a chemist and a missing name." },
            new[] { "sy_mcallister",
                "Sy takes the chair like a bunker door closing: the corridor is sealed and every road runs through him.",
                "Sy trades the bunker for a boardroom; Tam's routes become a licensed haulage company.",
                "The bunker runner runs out of road; the case file seals the door behind him.",
                "Sy slips out the back of the bunker one last time; Tam keeps the keys and the silence." },
            new[] { "priya_raman",
                "Priya takes the chair with her name restored; the corridor's arithmetic is finally done by a professor.",
                "Priya gets her chair, an academic one; the university apologises, and Kiran frames the letter.",
                "The disgraced professor is disgraced twice; the accounting chair goes to someone with cleaner books.",
                "Priya leaves her name on the blackboard and walks out of Cedar Crest; Kiran keeps the chalk." },
            new[] { "mo_baptiste",
                "Mo takes the chair with his pantry ledger in his apron; the corridor eats at the chef's table tonight.",
                "Mo opens a real restaurant, licensed and clean, with the A.K. page on the wall as a receipt.",
                "The pantry chef's books burn with the rest; Mel saves the recipe box, and that is all.",
                "Mo leaves Mel the pantry and the recipes and walks out of New York with a new name." }
        };

        /// <summary>Characters with an authored per-character epilogue (20).</summary>
        public static int Count { get { return Table.Length; } }

        /// <summary>True when the character has a per-character epilogue for the ending.</summary>
        public static bool Has(string endingId, string characterId)
        {
            return EndingIndex(endingId) >= 0 && Row(characterId) != null;
        }

        /// <summary>The fixed generic epilogue for an ending (same copy as EndingUI shows today); "" for an unknown id.</summary>
        public static string Generic(string endingId)
        {
            switch (endingId)
            {
                case EndingUntouchable: return GenericIronDon;
                case EndingKingpin: return GenericKingpin;
                case EndingFall: return GenericFall;
                case EndingGhost: return GenericGhost;
                default: return "";
            }
        }

        /// <summary>
        /// The character's epilogue for the ending; the generic epilogue for a legacy run ("" or
        /// unknown characterId); "" for an unknown ending id.
        /// </summary>
        public static string Epilogue(string endingId, string characterId)
        {
            int ending = EndingIndex(endingId);
            if (ending < 0) return "";
            string[] row = Row(characterId);
            if (row == null) return Generic(endingId);
            return row[ending];
        }

        private static int EndingIndex(string endingId)
        {
            if (endingId == EndingUntouchable) return 1;
            if (endingId == EndingKingpin) return 2;
            if (endingId == EndingFall) return 3;
            if (endingId == EndingGhost) return 4;
            return -1;
        }

        private static string[] Row(string characterId)
        {
            if (string.IsNullOrEmpty(characterId)) return null;
            for (int i = 0; i < Table.Length; i++)
            {
                if (Table[i] != null && Table[i][0] == characterId) return Table[i];
            }
            return null;
        }
    }
}
