using System;
using System.Collections.Generic;
using System.Globalization;

namespace Underlord.UI
{
    /// <summary>
    /// Pure, engine-free copy formatters for the L8-L10 screens (docs/narrative/hud-spec.md
    /// section 23, copy from docs/narrative/level8-10-syndicate.md). Same pattern as
    /// WarRoomFormat: assembly UL.Gameplay, namespace Underlord.UI, BCL only (no UnityEngine, no
    /// Underlord.Core types) so the EditMode fixture (UL.Tests.EditMode references UL.Core +
    /// UL.Gameplay) can test every line directly and the Unity scenes can use it from UL.UI.
    ///
    /// Sections: tab strip (23.0), nemesis dossier (23.1), Sit-Down negotiation (23.2), shell
    /// companies (23.3), RICO case file + endings strip (23.4), ending screen (23.5), storylets
    /// (23.6), mods (23.7). Every function is null-safe (null strings read as "") and returns a
    /// stable line built from the numeric/string arguments the caller reads from Core
    /// (GameManager / BalanceConfig) - no state lives here. Where the narrative copy and the
    /// landed Core disagree, Core wins (weights, thresholds, names) and the format takes the
    /// Core value as a parameter (see the notebook handoff for the list).
    /// </summary>
    public static class SyndicateFormat
    {
        private const string Sep = " · ";

        private static string N(long value)
        {
            return value.ToString("N0", CultureInfo.InvariantCulture);
        }

        private static string I(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        private static string Clean(string text)
        {
            return text == null ? "" : text.Trim();
        }

        private static int Clamp(int value, int min, int max)
        {
            if (max < min) return min;
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        // =================================================================== tab strip (23.0)

        /// <summary>Total War Room tabs once the L8-L10 extension is wired (6 old + 5 new).</summary>
        public const int TabCount = 11;

        /// <summary>First extended tab index (6 = Nemesis; WarRoomFormat.TabCount is 6).</summary>
        public const int ExtendedTabStart = 6;
        public const int TabNemesis = 6;
        public const int TabShells = 7;
        public const int TabCaseFile = 8;
        public const int TabStories = 9;
        public const int TabMods = 10;

        /// <summary>Hint shown when the extended tab strip (11 tabs) is wired (hud-spec 23.0).</summary>
        public const string ExtendedHint = "[1-9] tab · [0] Stories · [M] Mods · [Q/E] cycle · [Up/Down] row · [A/D] act · [Enter] confirm · [Esc] close";

        /// <summary>Labels for tabs 6..10 (index = tabIndex - ExtendedTabStart). The 0 key opens Stories.</summary>
        public static readonly string[] TabLabels = { "7 Nemesis", "8 Shells", "9 Case File", "0 Stories", "M Mods" };

        private static readonly string[] TabWords = { "Nemesis", "Shells", "Case File", "Stories", "Mods" };

        /// <summary>"> 7 Nemesis" when active, "7 Nemesis" otherwise; "" outside 6..10.</summary>
        public static string TabLabel(int tabIndex, bool active)
        {
            if (tabIndex < ExtendedTabStart || tabIndex >= TabCount) return "";
            string label = TabLabels[tabIndex - ExtendedTabStart];
            return active ? "> " + label : label;
        }

        /// <summary>Word-only tab name ("Nemesis", "Shells", "Case File", "Stories", "Mods"); "" outside 6..10.</summary>
        public static string TabWord(int tabIndex)
        {
            if (tabIndex < ExtendedTabStart || tabIndex >= TabCount) return "";
            return TabWords[tabIndex - ExtendedTabStart];
        }

        // =================================================================== nemesis dossier (23.1)

        public const int NemesisMaxRows = 6;
        public const int NemesisGrudgeWordMin = 25;
        public const int NemesisCoupPlottingMin = 50;
        public const string NemesisEmptyLine = "No rivals on the board yet — take a second city and they will notice.";

        public static readonly string[] NemesisArchetypeIds = { "kingpin", "fixer", "butcher", "ghost", "warden", "heiress" };
        public static readonly string[] NemesisTraitIds = { "skimmer", "grudge_keeper", "snitch", "coup_plotter", "kingmaker", "cold_blooded" };

        /// <summary>"Kingpin" / "Fixer" / "Butcher" / "Ghost" / "Warden" / "Heiress"; "" for empty.</summary>
        public static string ArchetypeName(string archetypeId)
        {
            switch (Clean(archetypeId).ToLowerInvariant())
            {
                case "kingpin": return "Kingpin";
                case "fixer": return "Fixer";
                case "butcher": return "Butcher";
                case "ghost": return "Ghost";
                case "warden": return "Warden";
                case "heiress": return "Heiress";
                default: return "";
            }
        }

        /// <summary>"Skimmer" / "Grudge Keeper" / "Snitch" / "Coup Plotter" / "Kingmaker" / "Cold Blooded".</summary>
        public static string TraitName(string traitId)
        {
            switch (Clean(traitId).ToLowerInvariant())
            {
                case "skimmer": return "Skimmer";
                case "grudge_keeper": return "Grudge Keeper";
                case "snitch": return "Snitch";
                case "coup_plotter": return "Coup Plotter";
                case "kingmaker": return "Kingmaker";
                case "cold_blooded": return "Cold Blooded";
                default: return "";
            }
        }

        /// <summary>
        /// One-line trait effect, aligned to the landed Core tunables (BalanceConfig nemesis block,
        /// defaults): skimmer 5 % of owned stockpile in their city/day; grudge_keeper grudge x2;
        /// snitch +5 Heat +5 audit heat/day and 15 %/day to file ev_04; coup_plotter +10 coup/day,
        /// at 100 -20 integrity on your sites and one non-HQ site flips; kingmaker +1 rival
        /// aggression/day (cap +25); cold_blooded strike chance -25 % (-250 per mille).
        /// </summary>
        public static string TraitEffect(string traitId)
        {
            switch (Clean(traitId).ToLowerInvariant())
            {
                case "skimmer": return "Skims 5 % of your stockpile in their city every day — a quiet leak in your till.";
                case "grudge_keeper": return "Never forgets a slight; grudge grows twice as fast (x2 a day).";
                case "snitch": return "Talks to the Feds: +5 Heat and +5 audit heat every day, with a 15 %/day chance to file evidence ev_04.";
                case "coup_plotter": return "Plots a coup: +10 coup progress a day; at 100 % your sites lose 20 integrity and one non-HQ site flips to them.";
                case "kingmaker": return "Makes other bosses bolder: +1 rival aggression a day in their city (cap +25).";
                case "cold_blooded": return "Skips the warning shot — a strike against them is 25 % less likely to land (-250 per mille).";
                default: return "";
            }
        }

        /// <summary>State word from the Core nemesis state (defeated / truce / coup plot / grudge level).</summary>
        public static string NemesisWord(bool defeated, bool inTruce, int grudge, int coupProgress)
        {
            if (defeated) return "Defeated";
            if (inTruce) return "Truce";
            if (coupProgress >= NemesisCoupPlottingMin) return "Plotting";
            if (grudge >= NemesisGrudgeWordMin) return "Grudge";
            return "Watching";
        }

        /// <summary>State word -> WarTone (Defeated Green, Truce Muted, Plotting Red, Grudge Amber, Watching Neutral).</summary>
        public static WarTone NemesisTone(bool defeated, bool inTruce, int grudge, int coupProgress)
        {
            if (defeated) return WarTone.Green;
            if (inTruce) return WarTone.Muted;
            if (coupProgress >= NemesisCoupPlottingMin) return WarTone.Red;
            if (grudge >= NemesisGrudgeWordMin) return WarTone.Amber;
            return WarTone.Neutral;
        }

        /// <summary>"Don Marchetti · Kingpin".</summary>
        public static string NemesisNameLine(string displayName, string archetypeId)
        {
            string name = Clean(displayName);
            string arch = ArchetypeName(archetypeId);
            if (arch.Length == 0) return name;
            return name.Length == 0 ? arch : name + Sep + arch;
        }

        /// <summary>"Red Mesa · Cold Blooded · Grudge 10".</summary>
        public static string NemesisMetaLine(string cityName, string traitId, int grudge)
        {
            string city = Clean(cityName);
            string trait = TraitName(traitId);
            string line = city;
            if (trait.Length > 0) line += (line.Length > 0 ? Sep : "") + trait;
            line += (line.Length > 0 ? Sep : "") + "Grudge " + I(Clamp(grudge, 0, 100));
            return line;
        }

        /// <summary>"Skim 5%/day · Coup 0% · Snitch low" (Core-derived: only a skimmer skims, a snitch is the high informant risk).</summary>
        public static string NemesisRiskLine(string traitId, int skimPercent, int coupProgress, bool snitch)
        {
            bool skims = Clean(traitId).ToLowerInvariant() == "skimmer";
            bool isSnitch = snitch || Clean(traitId).ToLowerInvariant() == "snitch";
            string skim = skims ? "Skim " + I(Clamp(skimPercent, 0, 100)) + "%/day" : "Skim none";
            return skim + Sep + "Coup " + I(Clamp(coupProgress, 0, 100)) + "%" + Sep + "Snitch " + (isSnitch ? "high" : "low");
        }

        /// <summary>Full dossier row line: "Don Marchetti · Kingpin | Ashford · Skimmer · Grudge 10 | Watching | Skim 5%/day · Coup 0% · Snitch low".</summary>
        public static string NemesisRowLine(string displayName, string archetypeId, string cityName, string traitId, int grudge, int coupProgress, int skimPercent, string stateWord)
        {
            string name = NemesisNameLine(displayName, archetypeId);
            string meta = NemesisMetaLine(cityName, traitId, grudge);
            string risk = NemesisRiskLine(traitId, skimPercent, coupProgress, false);
            string state = Clean(stateWord);
            return name + " | " + meta + " | " + state + " | " + risk;
        }

        /// <summary>"Truce for 24 more ticks" while the truce runs; "" otherwise.</summary>
        public static string NemesisTruceLine(long truceUntilTick, long tick)
        {
            long left = truceUntilTick - tick;
            if (left <= 0) return "";
            return "Truce for " + I((int)Math.Min(int.MaxValue, left)) + " more ticks";
        }

        /// <summary>"60%" for 600 per mille, "35%" for 350, "12.5%" for 125 (one decimal only when needed).</summary>
        public static string ChanceWord(int perMille)
        {
            int clamped = Clamp(perMille, 0, 1000);
            double percent = clamped / 10.0;
            return percent.ToString("0.#", CultureInfo.InvariantCulture) + "%";
        }

        /// <summary>"Strike: $150 dirty + 10 Heat · 60% chance · grudge +15".</summary>
        public static string NemesisStrikePreview(int costDirty, int heatCost, int chancePerMille, int grudgeGain)
        {
            return "Strike: $" + I(costDirty) + " dirty + " + I(heatCost) + " Heat" + Sep + ChanceWord(chancePerMille) + " chance" + Sep + "grudge +" + I(grudgeGain);
        }

        /// <summary>"Strike Don Marchetti? $150 dirty + 10 Heat · 60% chance · grudge +15 · [Enter] yes · [Esc] no".</summary>
        public static string NemesisStrikeConfirmLine(string displayName, int costDirty, int heatCost, int chancePerMille, int grudgeGain)
        {
            return "Strike " + Clean(displayName) + "? $" + I(costDirty) + " dirty + " + I(heatCost) + " Heat" + Sep + ChanceWord(chancePerMille) + " chance" + Sep + "grudge +" + I(grudgeGain) + " · [Enter] yes · [Esc] no";
        }

        /// <summary>Action line for the selected nemesis (strike confirm line while armed).</summary>
        public static string NemesisActionLine(string displayName, bool confirmingStrike, int costDirty, int heatCost, int chancePerMille, int grudgeGain)
        {
            if (confirmingStrike) return NemesisStrikeConfirmLine(displayName, costDirty, heatCost, chancePerMille, grudgeGain);
            return "[S] Sit-Down · [K] Strike " + Clean(displayName) + " — $" + I(costDirty) + " dirty + " + I(heatCost) + " Heat" + Sep + ChanceWord(chancePerMille) + " chance";
        }

        /// <summary>Dossier line: catalog description + "Trait: &lt;Trait&gt; — &lt;effect&gt;".</summary>
        public static string NemesisDossierLine(string description, string traitId)
        {
            string desc = Clean(description);
            string trait = TraitName(traitId);
            string traitLine = trait.Length > 0 ? "Trait: " + trait + " — " + TraitEffect(traitId) : "";
            if (desc.Length == 0) return traitLine;
            if (traitLine.Length == 0) return desc;
            return desc + " " + traitLine;
        }

        /// <summary>"Defeating Don Marchetti pays $300 dirty and +10 Respect."</summary>
        public static string NemesisDefeatLine(string displayName, int rewardDirty, int rewardRespect)
        {
            return "Defeating " + Clean(displayName) + " pays $" + I(rewardDirty) + " dirty and +" + I(rewardRespect) + " Respect.";
        }

        /// <summary>"Nemeses · 6 bosses · 1 Sit-Down waiting" (waiting = an active Core sit-down; Core has no request flag).</summary>
        public static string NemesisHeader(int bosses, int sitDownWaiting)
        {
            return "Nemeses" + Sep + I(bosses) + " bosses" + Sep + I(sitDownWaiting) + " Sit-Down waiting";
        }

        // =================================================================== Sit-Down (23.2)

        public const int SitDownMoveCount = 6;
        public const int SitDownMaxLeverage = 100;
        public const int SitDownPips = 5;
        public const string SitDownKicker = "SIT-DOWN";
        public const string SitDownHint = "[1-6] move · [Enter] confirm · [Esc] walk out";
        public const string SitDownResultHint = "[Enter] close";
        public const string SitDownDeadlockLine = "Deadlock — neither of you blinks";
        public const string SitDownNoOpponentLine = "The boss isn't coming. The coffee's on you.";
        public const string SitDownEmptyLine = "No sit-down on the books — ask for one from the Nemesis page.";

        /// <summary>The six Core move ids in hud-spec order (SitDownMoves.All).</summary>
        public static readonly string[] SitDownMoveIds =
        {
            "demand_tribute", "offer_truce", "threaten", "reveal_leverage", "concede_territory", "walk_out"
        };

        private static readonly string[] SitDownMoveLabels =
        {
            "Demand tribute", "Offer truce", "Threaten", "Reveal leverage", "Concede territory", "Walk out"
        };

        private static readonly string[] SitDownMoveHints =
        {
            "You hold more leverage than they do.",
            "The Heat is climbing on both of you.",
            "You have leverage still on the table.",
            "You hold a card worth 2 leverage and need one more.",
            "You need a quiet border more than the block.",
            "The only winning move is the door."
        };

        private static readonly string[] SitDownMoveWhats =
        {
            "Asks for a cut of their city every cycle.",
            "Proposes a non-aggression pact — no raids for 10 days.",
            "Names the damage you can do: convoys, fronts, their lieutenants.",
            "Puts a card on the table: driver, debt, recipe, favor.",
            "Hands over one district for peace or a blind eye.",
            "Ends the Sit-Down. Nothing changes — except the grudge."
        };

        private static int MoveIndex(string moveId)
        {
            string id = Clean(moveId).ToLowerInvariant();
            for (int i = 0; i < SitDownMoveIds.Length; i++)
            {
                if (SitDownMoveIds[i] == id) return i;
            }
            return -1;
        }

        /// <summary>"Demand tribute" .. "Walk out"; "" for an unknown move id.</summary>
        public static string SitDownMoveLabel(string moveId)
        {
            int i = MoveIndex(moveId);
            return i < 0 ? "" : SitDownMoveLabels[i];
        }

        /// <summary>The "best when" sub-line for a move; "" for an unknown move id.</summary>
        public static string SitDownMoveHint(string moveId)
        {
            int i = MoveIndex(moveId);
            return i < 0 ? "" : SitDownMoveHints[i];
        }

        /// <summary>The one-line "what it does" for a move; "" for an unknown move id.</summary>
        public static string SitDownMoveWhat(string moveId)
        {
            int i = MoveIndex(moveId);
            return i < 0 ? "" : SitDownMoveWhats[i];
        }

        /// <summary>"> Demand tribute — You hold more leverage than they do." (selected rows get the "> " marker).</summary>
        public static string SitDownMoveLine(string moveId, bool selected)
        {
            string label = SitDownMoveLabel(moveId);
            if (label.Length == 0) return "";
            string hint = SitDownMoveHint(moveId);
            return (selected ? "> " : "") + label + (hint.Length > 0 ? " — " + hint : "");
        }

        /// <summary>Opponent opening line per archetype (narrative section 1.3; the boss speaks first).</summary>
        public static string SitDownOpeningLine(string archetypeId)
        {
            switch (Clean(archetypeId).ToLowerInvariant())
            {
                case "kingpin": return "In the capital we don't shout, we sign. Let's see which of us brought a pen.";
                case "fixer": return "I ran the numbers before you sat down. You're already behind.";
                case "butcher": return "You want to talk. I want to eat. Order something and talk fast.";
                case "ghost": return "I was never here. Tell me what I'm not hearing.";
                case "warden": return "My crew's paid, my docks are quiet, and you're the only problem I have left.";
                case "heiress": return "Daddy built this from nothing. I intend to keep it that way.";
                default: return "";
            }
        }

        /// <summary>"Don Marchetti · Ashford" (SIT_Title).</summary>
        public static string SitDownTitle(string nemesisName, string cityName)
        {
            string name = Clean(nemesisName);
            string city = Clean(cityName);
            if (name.Length == 0) return city;
            if (city.Length == 0) return name;
            return name + Sep + city;
        }

        /// <summary>"Round 1 — your move" / "Their move — Don Marchetti" (SIT_Round).</summary>
        public static string SitDownRoundLine(int round, bool yourMove, string nemesisName)
        {
            if (yourMove) return "Round " + I(Math.Max(1, round)) + " — your move";
            return "Their move — " + Clean(nemesisName);
        }

        /// <summary>"Round 3 of 5" counter shown in the action line.</summary>
        public static string SitDownRoundOf(int round, int rounds)
        {
            if (rounds < 1) rounds = 1;
            return "Round " + I(Clamp(round, 1, rounds)) + " of " + I(rounds);
        }

        /// <summary>"Your leverage 50 · Their leverage 50" (numbers only).</summary>
        public static string SitDownLeverageLine(int playerLeverage, int nemesisLeverage)
        {
            return "Your leverage " + I(Clamp(playerLeverage, 0, 100)) + Sep + "Their leverage " + I(Clamp(nemesisLeverage, 0, 100));
        }

        /// <summary>Leverage pips, five by default: 50 -> "■■■□□", 100 -> "■■■■■", 0 -> "□□□□□".</summary>
        public static string LeveragePips(int leverage, int pipCount = SitDownPips)
        {
            int pips = pipCount <= 0 ? SitDownPips : pipCount;
            int filled = (Clamp(leverage, 0, 100) * pips + 50) / 100;
            if (filled < 0) filled = 0;
            if (filled > pips) filled = pips;
            string s = "";
            for (int i = 0; i < pips; i++) s += i < filled ? "\u25A0" : "\u25A1";
            return s;
        }

        /// <summary>"Your leverage ■■■□□ 50" (pips + number + word, never colour-only).</summary>
        public static string SitDownYourLeverageLine(int leverage, int pipCount = SitDownPips)
        {
            int value = Clamp(leverage, 0, 100);
            return "Your leverage " + LeveragePips(value, pipCount) + " " + I(value);
        }

        /// <summary>"Their leverage ■■■□□ 50".</summary>
        public static string SitDownTheirLeverageLine(int leverage, int pipCount = SitDownPips)
        {
            int value = Clamp(leverage, 0, 100);
            return "Their leverage " + LeveragePips(value, pipCount) + " " + I(value);
        }

        /// <summary>"R1 you — Demand tribute · leverage 65 vs 55" (oldest -> newest in SIT_Log).</summary>
        public static string SitDownLogRow(int round, string moveId, int playerLeverage, int nemesisLeverage)
        {
            string label = SitDownMoveLabel(moveId);
            if (label.Length == 0) label = Clean(moveId);
            return "R" + I(Math.Max(1, round)) + " you — " + label + Sep + "leverage " + I(Clamp(playerLeverage, 0, 100)) + " vs " + I(Clamp(nemesisLeverage, 0, 100));
        }

        /// <summary>"Tribute" / "Truce" / "Breakdown" / "Walked out" for a Core sit-down outcome; "" otherwise.</summary>
        public static string SitDownOutcomeWord(string outcome)
        {
            switch (Clean(outcome).ToLowerInvariant())
            {
                case "tribute": return "Tribute";
                case "truce": return "Truce";
                case "breakdown": return "Breakdown";
                case "walk_out": return "Walked out";
                default: return "";
            }
        }

        /// <summary>
        /// Result banner (SIT_Result line 1) per Core lastOutcome: tribute / truce / breakdown /
        /// walk_out. "" when the id is not a finished outcome (e.g. "begun" or a move id).
        /// </summary>
        public static string SitDownOutcomeLine(string outcome, string nemesisName)
        {
            string name = Clean(nemesisName);
            switch (Clean(outcome).ToLowerInvariant())
            {
                case "tribute": return (name.Length > 0 ? name : "The boss") + " slides the napkin back — terms accepted.";
                case "truce": return (name.Length > 0 ? name : "The boss") + " nods once across the table — truce signed.";
                case "breakdown": return "Nobody moves for a long ten seconds. You leave the coffee getting cold.";
                case "walk_out": return "The booth goes quiet. " + (name.Length > 0 ? name : "The boss") + " stands, drops a bill on the table, and leaves.";
                default: return "";
            }
        }

        /// <summary>
        /// Result banner line 2: the world effect the Core rule actually applied ("$250 dirty ·
        /// truce 72 ticks", "Grudge +15 · evidence ev_09 filed", ...).
        /// </summary>
        public static string SitDownOutcomeDetail(string outcome, int tributeDirty, int truceTicks, int breakdownGrudge)
        {
            switch (Clean(outcome).ToLowerInvariant())
            {
                case "tribute": return "Tribute $" + I(tributeDirty) + " dirty" + Sep + "truce " + I(truceTicks) + " ticks" + Sep + "grudge down.";
                case "truce": return "Truce for " + I(truceTicks) + " ticks" + Sep + "grudge down" + Sep + "standing up.";
                case "breakdown": return "Grudge +" + I(breakdownGrudge) + Sep + "evidence ev_09 filed on the case file.";
                case "walk_out": return "Nothing signed — the sit-down is over.";
                default: return "";
            }
        }

        // =================================================================== shell companies (23.3)

        public const int ShellTierCount = 4;
        public const string ShellEmptyLine = "No shells yet — clean money can wait.";
        public const string ShellAllFormedLine = "All four shells formed — the books look like a family reunion.";

        /// <summary>The four tiers in hud-spec order (ShellTiers.All).</summary>
        public static readonly string[] ShellTierIds = { "corner_store", "holding_co", "trust", "foundation" };

        /// <summary>"Corner Store" / "Holding Co." / "Family Trust" / "Charitable Foundation"; "" for unknown.</summary>
        public static string ShellTierName(string tierId)
        {
            switch (Clean(tierId).ToLowerInvariant())
            {
                case "corner_store": return "Corner Store";
                case "holding_co": return "Holding Co.";
                case "trust": return "Family Trust";
                case "foundation": return "Charitable Foundation";
                default: return "";
            }
        }

        /// <summary>Audit risk word from per-mille risk: Low &lt;= 15, Medium &lt;= 25, Medium-high &lt;= 40, else High.</summary>
        public static string ShellRiskWord(int riskPerMille)
        {
            if (riskPerMille <= 15) return "Low";
            if (riskPerMille <= 25) return "Medium";
            if (riskPerMille <= 40) return "Medium-high";
            return "High";
        }

        /// <summary>"$1,200 / day — property management with three phones." (narrative section 2).</summary>
        public static string ShellCapacityLine(string tierId, int dailyCapacity)
        {
            string hint;
            switch (Clean(tierId).ToLowerInvariant())
            {
                case "corner_store": hint = "a busy till and a forgiving landlord."; break;
                case "holding_co": hint = "property management with three phones."; break;
                case "trust": hint = "a name with lawyers behind it."; break;
                case "foundation": hint = "galas, grants and a very clean board."; break;
                default: hint = ""; break;
            }
            string cap = "$" + N(Math.Max(0, dailyCapacity)) + " / day";
            return hint.Length > 0 ? cap + " — " + hint : cap;
        }

        /// <summary>"Medium audit risk — the first audit is a letter; the second is a visitor."</summary>
        public static string ShellRiskLine(int riskPerMille, string tierId)
        {
            string note;
            switch (Clean(tierId).ToLowerInvariant())
            {
                case "corner_store": note = "the health inspector notices, the IRS doesn't."; break;
                case "holding_co": note = "the first audit is a letter; the second is a visitor."; break;
                case "trust": note = "trusts are quiet until a clerk reads the beneficiaries."; break;
                case "foundation": note = "large gifts attract large questions."; break;
                default: note = ""; break;
            }
            string head = ShellRiskWord(riskPerMille) + " audit risk";
            return note.Length > 0 ? head + " — " + note : head;
        }

        /// <summary>"Never audited" / "Audited 1 time" / "Audited 3 times".</summary>
        public static string ShellAuditedLine(int audited)
        {
            if (audited <= 0) return "Never audited";
            return "Audited " + I(audited) + (audited == 1 ? " time" : " times");
        }

        /// <summary>"Shell companies · 2 of 4 formed · $1,500 / day capacity".</summary>
        public static string ShellHeader(int formed, int total, int capacityPerDay)
        {
            return "Shell companies" + Sep + I(Math.Max(0, formed)) + " of " + I(Math.Max(1, total)) + " formed" + Sep + "$" + N(Math.Max(0, capacityPerDay)) + " / day capacity";
        }

        /// <summary>"Holding Co. · Open · $1,200 / day · Medium audit risk · $8,000 clean" (state word Open / Not formed).</summary>
        public static string ShellRowLine(bool open, string tierId, int dailyCapacity, int riskPerMille, int setupCost)
        {
            return ShellTierName(tierId) + Sep + (open ? "Open" : "Not formed") + Sep + "$" + N(Math.Max(0, dailyCapacity)) + " / day" + Sep + ShellRiskWord(riskPerMille) + " audit risk" + Sep + "$" + N(Math.Max(0, setupCost)) + " clean";
        }

        /// <summary>Detail line: capacity hint + risk note + audited count.</summary>
        public static string ShellDetailLine(bool open, string tierId, int dailyCapacity, int riskPerMille, int audited)
        {
            string line = ShellCapacityLine(tierId, dailyCapacity) + Sep + ShellRiskLine(riskPerMille, tierId);
            if (open) line += Sep + ShellAuditedLine(audited);
            return line;
        }

        /// <summary>"Form Shell Holding Co. in Ashford? [Enter] yes · [Esc] no".</summary>
        public static string ShellFormPromptLine(string tierId, string cityName)
        {
            string name = ShellTierName(tierId);
            string city = Clean(cityName);
            string where = city.Length > 0 ? " in " + city : "";
            return "Form Shell " + (name.Length > 0 ? name : Clean(tierId)) + where + "? [Enter] yes · [Esc] no";
        }

        /// <summary>Action line: "Form Holding Co. in Ashford — $1,500 clean · $600 / day · [Enter]" or the confirm prompt, or "Holding Co. is open in Red Mesa." for an open tier.</summary>
        public static string ShellActionLine(bool open, string tierId, string cityName, int setupCost, bool confirming)
        {
            string name = ShellTierName(tierId);
            if (open) return name + " is open in " + Clean(cityName) + ".";
            if (confirming) return ShellFormPromptLine(tierId, cityName);
            string city = Clean(cityName);
            string where = city.Length > 0 ? " in " + city : "";
            return "Form " + name + where + " — $" + N(Math.Max(0, setupCost)) + " clean" + Sep + "[Enter]";
        }

        /// <summary>"City: Ashford" (the shell city picker line).</summary>
        public static string ShellCityLine(string cityName)
        {
            string city = Clean(cityName);
            return city.Length > 0 ? "City: " + city : "";
        }

        // =================================================================== RICO case file (23.4)

        public const int CaseNodeCount = 10;
        public const int CaseTotalWeight = 20;
        public const string CaseEmptyLine = "Case file is empty — keep your head down and it stays that way.";
        public const int CaseFallWeight = 18;
        public const string CaseNoteIdle = "Task-force raids at 18 / 20";
        public const string CaseNoteFull = "Case file at 18 — the feds are on the way.";

        public static readonly string[] CaseEvidenceIds = { "ev_01", "ev_02", "ev_03", "ev_04", "ev_05", "ev_06", "ev_07", "ev_08", "ev_09", "ev_10" };

        // Core weights (balance.evidenceWeights default: 3,2,2,3,2,2,2,2,1,1 - sum 20).
        public static readonly int[] CaseDefaultWeights = { 3, 2, 2, 3, 2, 2, 2, 2, 1, 1 };

        // Keyed to the landed Core CaseFileRules.Labels order (evidence id -> label):
        //   ev_01 wiretap transcript (w3) · ev_02 undercover buyer (w2) · ev_03 convoy manifest (w2)
        //   ev_04 informant statement (w3) · ev_05 shell ledger (w2) · ev_06 bribe receipts (w2)
        //   ev_07 RICO seizure record (w2) · ev_08 coup witness statement (w2)
        //   ev_09 sit-down witness (w1) · ev_10 booking sheet (w1)
        private static readonly string[] CaseTitles =
        {
            "Wiretap Transcripts", "Undercover Buys", "Convoy Manifests", "Informant Statement", "Shell-Company Ledgers",
            "Bribe Receipts", "RICO Seizure Record", "Coup Witness Statement", "Sit-Down Witness", "Booking Sheet"
        };

        private static readonly string[] CaseDescriptions =
        {
            "Four hours of your voice saying 'don't put that on the books.'",
            "Three marked bills and a pair of very clean boots.",
            "Six pallets, one signature, and a weigh station receipt.",
            "A signed statement from a man who used to know you.",
            "The Corner Store's books show rent from a building that doesn't exist.",
            "A sheriff's campaign donation, signed, dated, and photographed.",
            "An itemised inventory of everything the task force carried out of your office.",
            "A statement from your own man about the night the district nearly flipped.",
            "A waitress remembers who sat where and which one slid the napkin back.",
            "Your name on a county blotter, plain as a receipt."
        };

        private static readonly string[] CaseSources =
        {
            "Wiretap planted and not swept",
            "A sale to an undercover buyer",
            "A convoy intercepted at a weigh station",
            "A snitch nemesis leaks, or a Mutinous lieutenant talks",
            "A shell company is audited",
            "A friendly civic pillar's receipts",
            "A RICO Task Force seizure",
            "A nemesis coup completes in one of your cities",
            "A Sit-Down ends in a breakdown",
            "Jail booking at the county lock-up"
        };

        private static readonly string[] CaseDefences =
        {
            "Sweep the tap — the transcript becomes 'unknown voices in a diner.'",
            "Burn the stash house — the buy loses its address.",
            "Burn the manifest — the truck becomes 'empty, stolen.'",
            "Intimidate the witness until the statement is retracted.",
            "Bribe the clerk to lose the ledger — the audit closes itself.",
            "Call it a campaign donation — the pillar's own books back you.",
            "Contest the seizure — the warrant had the wrong street number.",
            "Discredit the witness — he's been drinking with the other side.",
            "Quietly buy the booth's camera footage before the feds do.",
            "Lose the carbon copy — the clerk owes you a favour."
        };

        private static readonly string[] CaseActionLabels =
        {
            "sweep the tap", "burn the stash house", "burn the manifest", "intimidate the witness", "bribe the clerk",
            "call it a campaign donation", "contest the seizure", "discredit the witness", "buy the footage", "lose the carbon copy"
        };

        private static int CaseIndex(string evidenceId)
        {
            string id = Clean(evidenceId).ToLowerInvariant();
            switch (id)
            {
                case "ev_01": return 0;
                case "ev_02": return 1;
                case "ev_03": return 2;
                case "ev_04": return 3;
                case "ev_05": return 4;
                case "ev_06": return 5;
                case "ev_07": return 6;
                case "ev_08": return 7;
                case "ev_09": return 8;
                case "ev_10": return 9;
                default: return -1;
            }
        }

        /// <summary>"Wiretap Transcripts" .. "Testimony"; "" for an unknown id.</summary>
        public static string CaseEvidenceTitle(string evidenceId)
        {
            int i = CaseIndex(evidenceId);
            return i < 0 ? "" : CaseTitles[i];
        }

        /// <summary>The node description (narrative section 4).</summary>
        public static string CaseEvidenceDescription(string evidenceId)
        {
            int i = CaseIndex(evidenceId);
            return i < 0 ? "" : CaseDescriptions[i];
        }

        /// <summary>How the node is obtained (narrative section 4).</summary>
        public static string CaseEvidenceSource(string evidenceId)
        {
            int i = CaseIndex(evidenceId);
            return i < 0 ? "" : CaseSources[i];
        }

        /// <summary>Counter-play / defence copy (narrative section 4).</summary>
        public static string CaseEvidenceDefence(string evidenceId)
        {
            int i = CaseIndex(evidenceId);
            return i < 0 ? "" : CaseDefences[i];
        }

        /// <summary>Short action label without the word Dismiss: "sweep the tap", "bribe the clerk", ...</summary>
        public static string CaseActionLabel(string evidenceId)
        {
            int i = CaseIndex(evidenceId);
            return i < 0 ? "" : CaseActionLabels[i];
        }

        /// <summary>Core default weight for the node (3,2,2,3,2,2,2,2,1,1); 0 for an unknown id.</summary>
        public static int CaseDefaultWeight(string evidenceId)
        {
            int i = CaseIndex(evidenceId);
            return i < 0 ? 0 : CaseDefaultWeights[i];
        }

        /// <summary>Case-file percentage (rounded integer 0..100) of weight / capacity; capacity &lt;= 0 reads 100.</summary>
        public static int CasePercent(int weight, int capacity)
        {
            if (capacity <= 0) return weight <= 0 ? 0 : 100;
            int w = Clamp(weight, 0, capacity);
            int pct = (int)Math.Round(100.0 * w / capacity, MidpointRounding.AwayFromZero);
            return Clamp(pct, 0, 100);
        }

        /// <summary>"RICO case file · 62%".</summary>
        public static string CaseHeader(int weight, int capacity)
        {
            return "RICO case file" + Sep + I(CasePercent(weight, capacity)) + "%";
        }

        /// <summary>
        /// "Task-force raids at 18 / 20" while the file is below the Core conviction weight, and the
        /// red note "Case file at 18 — the feds are on the way." from the fall threshold on. Core
        /// convicts at caseWeightFallThreshold (18 of 20 weight = 90 %), never at a literal 100 %.
        /// </summary>
        public static string CaseNote(int weight, int capacity)
        {
            return CaseNote(weight, CaseFallWeight, capacity > 0 ? capacity : CaseTotalWeight);
        }

        /// <summary>Same note with explicit thresholds (capacity defaults to 20 when &lt;= 0).</summary>
        public static string CaseNote(int weight, int fallThreshold, int capacity)
        {
            int cap = capacity > 0 ? capacity : CaseTotalWeight;
            int threshold = fallThreshold > 0 ? fallThreshold : CaseFallWeight;
            if (weight >= threshold) return "Case file at " + I(threshold) + " — the feds are on the way.";
            return "Task-force raids at " + I(threshold) + " / " + I(cap);
        }

        /// <summary>One row: "Wiretap Transcripts · Weight 2 · Known" / "... · Not on file".</summary>
        public static string CaseRowLine(string evidenceId, int weight, bool known)
        {
            string title = CaseEvidenceTitle(evidenceId);
            if (title.Length == 0) return "";
            return title + Sep + "Weight " + I(Math.Max(0, weight)) + Sep + (known ? "Known" : "Not on file");
        }

        /// <summary>"&lt;how obtained&gt; · filed tick 120" or "&lt;how obtained&gt; · Not yet on file".</summary>
        public static string CaseObtainedLine(string evidenceId, bool known, long tickAcquired)
        {
            string source = CaseEvidenceSource(evidenceId);
            if (source.Length == 0) return "Not yet on file";
            if (!known) return source + Sep + "Not yet on file";
            return source + Sep + "filed tick " + I((int)Math.Min(int.MaxValue, Math.Max(0L, tickAcquired)));
        }

        /// <summary>"[D] Dismiss — sweep the tap · $150 clean".</summary>
        public static string CaseActionLine(string evidenceId, int dismissCostClean)
        {
            string label = CaseActionLabel(evidenceId);
            if (label.Length == 0) return "";
            return "[D] Dismiss — " + label + Sep + "$" + N(Math.Max(0, dismissCostClean)) + " clean";
        }

        /// <summary>"Dismiss Wiretap Transcripts? $150 clean · [Enter] yes · [Esc] no".</summary>
        public static string CaseDismissConfirmLine(string evidenceId, int dismissCostClean)
        {
            string title = CaseEvidenceTitle(evidenceId);
            return "Dismiss " + (title.Length > 0 ? title : Clean(evidenceId)) + "? $" + N(Math.Max(0, dismissCostClean)) + " clean · [Enter] yes · [Esc] no";
        }

        /// <summary>Selected node detail: description + defence copy.</summary>
        public static string CaseDetailLine(string evidenceId)
        {
            string desc = CaseEvidenceDescription(evidenceId);
            string defence = CaseEvidenceDefence(evidenceId);
            if (desc.Length == 0) return defence;
            if (defence.Length == 0) return desc;
            return desc + " " + defence;
        }

        /// <summary>Row tone: known heavy nodes red (weight &gt;= 3), known light nodes amber, absent nodes muted.</summary>
        public static WarTone CaseTone(bool known, int weight)
        {
            if (!known) return WarTone.Muted;
            return weight >= 3 ? WarTone.Red : WarTone.Amber;
        }

        /// <summary>"Law tier: RICO Task Force" from a Core LawTierRules label; "" when empty.</summary>
        public static string CaseLawLine(string tierLabel)
        {
            string label = Clean(tierLabel);
            return label.Length > 0 ? "Law tier: " + label : "";
        }

        /// <summary>"RICO task force unlocks at case weight 12." / "RICO task force active — case weight 14." / "RICO case at 90% — federal agents can convict."</summary>
        public static string CaseRicoNote(int weight, int ricoCaseWeight, int fallThreshold, int capacity)
        {
            if (weight >= fallThreshold) return "RICO case at " + I(CasePercent(weight, capacity)) + "% — federal agents can convict.";
            if (weight >= ricoCaseWeight) return "RICO task force active — case weight " + I(weight) + ".";
            return "RICO task force unlocks at case weight " + I(Math.Max(1, ricoCaseWeight)) + ".";
        }

        /// <summary>"Beat Cops" / "Vice &amp; Narcotics" / "State Troopers" / "RICO Task Force" from a LawTiers id.</summary>
        public static string LawTierName(string tierId)
        {
            switch (Clean(tierId).ToLowerInvariant())
            {
                case "beat_cops": return "Beat cops";
                case "vice_narcotics": return "Vice & Narcotics";
                case "state_troopers": return "State Troopers";
                case "rico_task_force": return "RICO Task Force";
                default: return "";
            }
        }

        /// <summary>"Law tier: State Troopers" from a LawTiers id.</summary>
        public static string LawTierLine(string tierId)
        {
            string name = LawTierName(tierId);
            return name.Length > 0 ? "Law tier: " + name : "";
        }

        /// <summary>Short Core effect note for a law tier.</summary>
        public static string LawTierNote(string tierId)
        {
            switch (Clean(tierId).ToLowerInvariant())
            {
                case "beat_cops": return "Heat decays a little faster every day.";
                case "vice_narcotics": return "Vice raids one of your sites on a day rollover.";
                case "state_troopers": return "Troopers raise convoy risk and weigh-station inspections.";
                case "rico_task_force": return "RICO seizures every third day rollover.";
                default: return "";
            }
        }

        // =================================================================== endings strip + ending screen (23.4 / 23.5)

        public const string EndingUntouchable = "ending_untouchable";
        public const string EndingKingpin = "ending_kingpin";
        public const string EndingFall = "ending_fall";
        public const string EndingGhost = "ending_ghost";

        public static readonly string[] EndingIds = { EndingUntouchable, EndingKingpin, EndingFall, EndingGhost };

        public const string EndingHint = "[Enter] return to title";
        public const string EndingReturnLabel = "Return to the title";

        /// <summary>Short name used in the ENDINGS strip: "Iron Don", "Legitimate Tycoon", "King of Ashes", "The Ghost".</summary>
        public static string EndingShortTitle(string endingId)
        {
            switch (Clean(endingId))
            {
                case EndingUntouchable: return "Iron Don";
                case EndingKingpin: return "Legitimate Tycoon";
                case EndingFall: return "King of Ashes";
                case EndingGhost: return "The Ghost";
                default: return "";
            }
        }

        /// <summary>Full title: "The Iron Don", "The Legitimate Tycoon", "King of Ashes", "The Ghost".</summary>
        public static string EndingTitle(string endingId)
        {
            switch (Clean(endingId))
            {
                case EndingUntouchable: return "The Iron Don";
                case EndingKingpin: return "The Legitimate Tycoon";
                case EndingFall: return "King of Ashes";
                case EndingGhost: return "The Ghost";
                default: return "";
            }
        }

        /// <summary>ENDING_Kicker: "ENDING · RICO CONVICTION" / "ENDING · BEAT THE CASE" / "ENDING · CLEAN GETAWAY" / "ENDING · GHOST".</summary>
        public static string EndingKicker(string endingId)
        {
            switch (Clean(endingId))
            {
                case EndingUntouchable: return "ENDING · BEAT THE CASE";
                case EndingKingpin: return "ENDING · CLEAN GETAWAY";
                case EndingFall: return "ENDING · RICO CONVICTION";
                case EndingGhost: return "ENDING · GHOST";
                default: return "";
            }
        }

        /// <summary>ENDING_Tagline (narrative section 4.1).</summary>
        public static string EndingTagline(string endingId)
        {
            switch (Clean(endingId))
            {
                case EndingUntouchable: return "BEAT THE CASE · THE HEARTLAND BOSS";
                case EndingKingpin: return "CLEAN MONEY · CLEAN HANDS · CLEAN GETAWAY";
                case EndingFall: return "RICO CONVICTION · THE EMPIRE BURNS";
                case EndingGhost: return "WALK AWAY · NEW NAME · NO FORWARDING ADDRESS";
                default: return "";
            }
        }

        /// <summary>ENDING_Epilogue (2-3 lines, narrative section 4.1).</summary>
        public static string EndingEpilogue(string endingId)
        {
            switch (Clean(endingId))
            {
                case EndingUntouchable: return "You walked out of the courthouse past reporters you own. In Ashford they tell it like it started with an RV. You never corrected them.";
                case EndingKingpin: return "The warehouses say 'logistics.' The stationery says 'Family Trust.' You're seen in a clean suit, and nobody remembers the other trousers.";
                case EndingFall: return "The case file closes at 18 of 20. The Heartland still smells like smoke. You made the front page — and the cell block.";
                case EndingGhost: return "The car was a rental. The name on the passport is new. Somewhere in another time zone, a man gets on a bus and doesn't look back.";
                default: return "";
            }
        }

        /// <summary>Requirement line for an ending (Core gate, narrative section 4.1).</summary>
        public static string EndingGateText(string endingId, int fallThreshold, int capacity, int kingpinShells, int kingpinLaunderTotal, int ghostDirty)
        {
            if (capacity <= 0) capacity = CaseTotalWeight;
            switch (Clean(endingId))
            {
                case EndingUntouchable: return "Control every city with the case file under " + I(fallThreshold) + " / " + I(capacity);
                case EndingKingpin: return "Finish the finale with " + I(kingpinShells) + " shells formed or $" + N(kingpinLaunderTotal) + " laundered";
                case EndingFall: return "Case file at " + I(fallThreshold) + " / " + I(capacity) + " with the RICO Task Force active";
                case EndingGhost: return "Walk away with $" + N(ghostDirty) + " dirty";
                default: return "";
            }
        }

        /// <summary>"✓" when that ending was reached, "available" when the gate is met now, "locked" otherwise.</summary>
        public static string EndingGateWord(string endingId, bool gateMet, bool reached)
        {
            if (reached) return "\u2713";
            return gateMet ? "available" : "locked";
        }

        /// <summary>"Endings: Iron Don locked · Legitimate Tycoon available · King of Ashes locked · The Ghost locked".</summary>
        public static string EndingsLine(bool gateUntouchable, bool gateKingpin, bool gateFall, bool gateGhost, string reachedEndingId)
        {
            string reached = Clean(reachedEndingId);
            return "Endings: "
                + EndingShortTitle(EndingUntouchable) + " " + EndingGateWord(EndingUntouchable, gateUntouchable, reached == EndingUntouchable) + Sep
                + EndingShortTitle(EndingKingpin) + " " + EndingGateWord(EndingKingpin, gateKingpin, reached == EndingKingpin) + Sep
                + EndingShortTitle(EndingFall) + " " + EndingGateWord(EndingFall, gateFall, reached == EndingFall) + Sep
                + EndingShortTitle(EndingGhost) + " " + EndingGateWord(EndingGhost, gateGhost, reached == EndingGhost);
        }

        /// <summary>"Day 214 · 8 cities · $412,000 dirty earned · case file 62%".</summary>
        public static string EndingStatsLine(int day, int cities, int dirtyEarned, int caseWeight, int capacity)
        {
            if (day < 1) day = 1;
            if (cities < 0) cities = 0;
            if (dirtyEarned < 0) dirtyEarned = 0;
            string cityWord = cities == 1 ? "1 city" : I(cities) + " cities";
            return "Day " + I(day) + Sep + cityWord + Sep + "$" + N(dirtyEarned) + " dirty earned" + Sep + "case file " + I(CasePercent(caseWeight, capacity)) + "%";
        }

        // =================================================================== storylets (23.6)

        public const int SideRowsPerPage = 6;
        public const int SideTemplateCount = 12;
        public const string SideEmptyLine = "No side work on the notice board — the director will find you when things line up.";

        private static readonly string[] SideIds =
        {
            "side_01", "side_02", "side_03", "side_04", "side_05", "side_06",
            "side_07", "side_08", "side_09", "side_10", "side_11", "side_12"
        };

        private static readonly string[] SideTitles =
        {
            "The Chili Cook-Off", "The RV Mission", "The Livestream", "Two Smokehouses", "The Mayor's IOU", "The Late-Night Phone Call",
            "The Schnauzer Inheritance", "Miss Heartland Pageant", "The Truck-Stop Preacher", "The Time Capsule", "The Bowling League", "The Farewell Tribute"
        };

        private static readonly string[] SideHooks =
        {
            "The county fair has judges, a trophy and an illicit spice extract with your name on it.",
            "A retired chemist's RV is parked in a Timberline cult's yard, and the cult thinks it's a gift from above.",
            "A Cedar Crest college kid is livestreaming your product to 4,000 viewers and calling it \"reviewing.\"",
            "Two BBQ smokehouses that hate each other both want to launder your cash.",
            "The Mayor owes the card room $12,000 and wants an extension — he offers a zoning inspection that never happens.",
            "A bartender says Darlene met a federal agent at a diner. She laughed at the wrong moment.",
            "A regular dies and leaves the Rusty Spur his dog, a lockbox and a note that says \"for the boy.\"",
            "The pageant needs a sponsor; the judge's nephew needs a crown.",
            "A preacher sells miracle tonic at a truck stop and it's your tonic with a cross on it.",
            "Ashford's 1962 time capsule turned up behind the courthouse with the late mayor's ledger in it.",
            "The rival's bowling league plays Fridays at the lanes next to your front.",
            "An East Coast Commission collector arrives unannounced with a polite hat and a list."
        };

        private static readonly string[] SideSteps1 =
        {
            "Bring a bottle of wired to the fairgrounds judge's tent.",
            "Hear out the retired chemist at the Ashford diner.",
            "Find his dorm before campus security does.",
            "Get a table at each one and hear the old feud out.",
            "Call the marker in at City Hall.",
            "Ask Darlene about the diner — or don't.",
            "Open the lockbox in the back office (combination is a year).",
            "Buy the sash and the banner.",
            "Buy a bottle and read the label.",
            "Get to the capsule before the county archivist does.",
            "Sponsor a team and roll with the enemy.",
            "Meet him in a public booth with coffee on the table."
        };

        private static readonly string[] SideSteps2 =
        {
            "Swap the judge's sample for a rival's jar before the bell.",
            "Get the RV back — buy it back, tow it back, or let a convoy do it.",
            "Trade him a box for the stream — or a quiet word with his dean.",
            "Reconcile them at the county fair — then name your terms.",
            "Trade the debt for a quiet inspection or a zoning favor.",
            "Confront her, bug her car, or feed her a fake shipment as a test.",
            "Find the dog's legal owner and the man's other heir before a court does.",
            "Let the judge's nephew win — or fix the ballot the other way.",
            "Offer him a franchise — or a warning.",
            "Decide who gets the ledger: you, the judge, or the fire.",
            "Win the league — or buy the lanes outright.",
            "Pay the tribute, stall him, or send him home with a receipt."
        };

        // Reward previews follow the landed Core seeder (CoreDataSeeder.SetStorylet side_01..side_12):
        // the non-prefixed worldEffects apply on choice 0, the alt: effects on choice 1.
        // Narrative titles/hooks/steps above are display labels for the same slots.
        private static readonly string[] SideRewardTexts =
        {
            "Take: +$80 dirty · Alt: +2 Respect",
            "Take: +$150 clean · Alt: +$60 dirty",
            "Take: +$120 dirty · Heat +5 · Alt: +3 Respect",
            "Take: +$200 clean · audit +5 · Alt: Heat +10",
            "Take: +$200 dirty · files ev_09 · Alt: +2 Respect",
            "Take: +$150 dirty · Alt: audit -5",
            "Take: +$100 dirty · morale +5 · Alt: +2 Respect",
            "Take: +3 Heartland Green units · Alt: +$50 dirty",
            "Take: +5 Respect · +$150 dirty · Alt: +$100 clean",
            "Take: +$120 clean · Heat -10 · Alt: +$80 dirty",
            "Take: +$250 clean · Alt: +4 Respect",
            "Take: +$200 dirty · +5 Respect · Alt: +$100 clean"
        };

        private static int SideIndex(string storyletId)
        {
            string id = Clean(storyletId).ToLowerInvariant();
            for (int i = 0; i < SideIds.Length; i++) if (SideIds[i] == id) return i;
            return -1;
        }

        /// <summary>All 12 template ids side_01..side_12.</summary>
        public static string[] SideStoryIds()
        {
            return (string[])SideIds.Clone();
        }

        /// <summary>"The Chili Cook-Off" .. "The Farewell Tribute"; falls back to the id for unknown storylets.</summary>
        public static string SideStoryTitle(string storyletId)
        {
            int i = SideIndex(storyletId);
            return i < 0 ? Clean(storyletId) : SideTitles[i];
        }

        /// <summary>Hook line ("The county fair has judges, ..."); "" for an unknown id.</summary>
        public static string SideStoryHook(string storyletId)
        {
            int i = SideIndex(storyletId);
            return i < 0 ? "" : SideHooks[i];
        }

        /// <summary>Choice 0 = Step 1 text, choice 1 = Step 2 text; "" for an unknown id or choice.</summary>
        public static string SideChoiceLabel(string storyletId, int choice)
        {
            int i = SideIndex(storyletId);
            if (i < 0) return "";
            if (choice == 0) return SideSteps1[i];
            if (choice == 1) return SideSteps2[i];
            return "";
        }

        /// <summary>Reward / risk preview line (narrative section 5).</summary>
        public static string SideStoryReward(string storyletId)
        {
            int i = SideIndex(storyletId);
            return i < 0 ? "" : SideRewardTexts[i];
        }

        /// <summary>Available / Active / Done / Locked from Core state (pending, eligible, ever fired).</summary>
        public static string SideStateWord(bool pending, bool eligible, bool hasHistory)
        {
            if (pending) return "Active";
            if (eligible) return "Available";
            if (hasHistory) return "Done";
            return "Locked";
        }

        /// <summary>State word -> WarTone.</summary>
        public static WarTone SideStateTone(string stateWord)
        {
            switch (Clean(stateWord).ToLowerInvariant())
            {
                case "active": return WarTone.Amber;
                case "available": return WarTone.Green;
                case "done": return WarTone.Muted;
                default: return WarTone.Neutral;
            }
        }

        /// <summary>"Active · The Chili Cook-Off" (state word first, like the quest rows).</summary>
        public static string SideRowLine(string stateWord, string title)
        {
            string state = Clean(stateWord);
            string name = Clean(title);
            if (state.Length == 0) return name;
            return state + Sep + name;
        }

        /// <summary>Detail line: hook + reward/risk preview.</summary>
        public static string SideDetailLine(string storyletId)
        {
            string hook = SideStoryHook(storyletId);
            string reward = SideStoryReward(storyletId);
            if (reward.Length == 0) return hook;
            return hook + Sep + "Reward: " + reward;
        }

        /// <summary>"Stories · 2 active · 12 templates".</summary>
        public static string SideHeader(int active, int templates)
        {
            return "Stories" + Sep + I(Math.Max(0, active)) + " active" + Sep + I(Math.Max(0, templates)) + " templates";
        }

        /// <summary>The active story card line (WAR_Story_Active); "" when nothing is pending.</summary>
        public static string SideActiveCard(string pendingStoryletId)
        {
            string id = Clean(pendingStoryletId);
            if (id.Length == 0) return "";
            string title = SideStoryTitle(id);
            string hook = SideStoryHook(id);
            string reward = SideStoryReward(id);
            string line = "Active · " + title;
            if (hook.Length > 0) line += " — " + hook;
            if (reward.Length > 0) line += Sep + "Reward: " + reward;
            return line;
        }

        /// <summary>Page count for the 12 templates at 6 rows/page (at least 1).</summary>
        public static int SidePageCount(int count)
        {
            if (count <= 0) return 1;
            return (count + SideRowsPerPage - 1) / SideRowsPerPage;
        }

        /// <summary>Story action line: armed confirm text, or the hinted resolve line, or "" when the selected row is not the pending story.</summary>
        public static string SideActionLine(string title, bool pending, bool confirming)
        {
            if (!pending) return "";
            string name = Clean(title);
            if (confirming) return "Resolve " + name + "? [1] Take the deal · [2] Pass · [Esc] no";
            return "[Enter] Resolve " + name + " · [1] Take the deal · [2] Pass";
        }

        // =================================================================== mods (23.7)

        public const int ModMaxRows = 8;
        public const string ModEmptyLine = "No mods loaded — drop *.json overrides into the Mods folder.";

        /// <summary>One mod file row (plain data, filled by the host from Core's ModJsonLoader; WarRoomUI holds the snapshot via SetMods).</summary>
        public sealed class ModSummary
        {
            public string fileName = "";
            public string keys = "";
            public bool loaded = true;
            public string error = "";

            public ModSummary() { }

            public ModSummary(string fileName, string keys, bool loaded, string error = "")
            {
                this.fileName = fileName ?? "";
                this.keys = keys ?? "";
                this.loaded = loaded;
                this.error = error ?? "";
            }

            public static ModSummary LoadedFile(string fileName, string keys)
            {
                return new ModSummary(fileName, keys, true, "");
            }

            public static ModSummary RejectedFile(string fileName, string error)
            {
                return new ModSummary(fileName, "", false, error ?? "");
            }
        }

        /// <summary>"Mods · 3 files loaded · 0 errors" (loaded = accepted files, errors = rejected files).</summary>
        public static string ModsHeader(IList<ModSummary> mods)
        {
            int loaded = 0;
            int errors = 0;
            if (mods != null)
            {
                for (int i = 0; i < mods.Count; i++)
                {
                    ModSummary m = mods[i];
                    if (m == null) continue;
                    if (m.loaded) loaded++;
                    else errors++;
                }
            }
            return "Mods" + Sep + I(loaded) + " files loaded" + Sep + I(errors) + " errors";
        }

        /// <summary>"Mods folder: /path/Mods/" (read-only path shown in game).</summary>
        public static string ModsFolderLine(string modsFolderPath)
        {
            string folder = Clean(modsFolderPath);
            return "Mods folder: " + (folder.Length > 0 ? folder : "persistentDataPath/Mods/");
        }

        /// <summary>"heartland_extra.json · Loaded" / "broken.json · Rejected".</summary>
        public static string ModRowLine(ModSummary mod)
        {
            if (mod == null) return "";
            string name = Clean(mod.fileName);
            if (name.Length == 0) name = "(unnamed)";
            return name + Sep + (mod.loaded ? "Loaded" : "Rejected");
        }

        /// <summary>Loaded: "Overrides: products 2 · cities 1 · events 4" (or "No overrides"); rejected: "Rejected — &lt;error&gt;".</summary>
        public static string ModDetailLine(ModSummary mod)
        {
            if (mod == null) return "";
            if (mod.loaded)
            {
                string keys = Clean(mod.keys);
                return keys.Length > 0 ? "Overrides: " + keys : "No overrides";
            }
            string error = Clean(mod.error);
            return error.Length > 0 ? "Rejected — " + error : "Rejected — unknown error";
        }

        /// <summary>Loaded Green, Rejected Red.</summary>
        public static WarTone ModTone(ModSummary mod)
        {
            if (mod == null) return WarTone.Muted;
            return mod.loaded ? WarTone.Green : WarTone.Red;
        }
    }
}
