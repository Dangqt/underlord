using System;
using System.Globalization;

namespace Underlord.UI
{
    /// <summary>
    /// Pure, engine-free copy for the system 8 law-enforcement runtime (CheckpointSpawner,
    /// SearchInteractable, system-8 HUD rows). No UnityEngine, no Core dependency — callers pass the
    /// already-resolved ids / numbers (InvestigationState string, FriskResult numbers, jail ticks).
    ///
    /// Checkpoint label: "Checkpoint" / "Troopers — bags and trunks" mirror
    /// WorldLabelPresets.Checkpoint / Hands("checkpoint") (the strings are repeated here as plain
    /// constants so this formatter stays pure BCL; Tools/HandsVerifier asserts the parity).
    ///
    /// State lines (docs/design/hands-loop.md §3.2):
    ///   clear               "Clear — nobody is looking"
    ///   investigating       "Investigating — troopers are watching"
    ///   under_arrest        "Under Arrest"
    ///   wanted              "WANTED — officers chase with tasers"
    ///   wanted_dead_or_alive "WANTED DEAD OR ALIVE — lethal force"
    ///   unknown / ""        -> the clear line
    ///
    /// Prompts (pills: "[E] " + prompt <= 36 -> prompt <= 32 chars):
    ///   body / vehicle, clean       "Face the search" / "Search the vehicle"
    ///   body / vehicle, contraband  "Face the search — 6 units" / "Search the vehicle — 6 units"
    ///   alternative keys line       "[E] Cooperate · [R] Run · [F] Shove · [G] Strike" (45 <= 64)
    ///
    /// Outcome rows (<= 64 chars):
    ///   passed        "Frisk: clean — on your way."
    ///   caught        "Frisk: 6 units seized · fined $120 · 8h"  (fine omitted when 0, jail omitted when 0)
    ///   resisted      "You ran — WANTED." / "You ran — WANTED DEAD OR ALIVE."
    ///   shove         "You shoved a trooper — WANTED."
    ///   lethal        "Lethal force authorised — WANTED DEAD OR ALIVE."
    ///   wanted timer  "WANTED · 12h left"
    /// U+2014 em dash, U+00B7 middle dot.
    /// </summary>
    public static class LawPromptFormat
    {
        public const string CheckpointTitle = "Checkpoint";                       // = WorldLabelPresets.CheckpointTitle
        public const string CheckpointSubtitle = "Troopers \u2014 bags and trunks"; // = WorldLabelPresets.CheckpointSubtitle
        public const string Separator = " \u2014 "; // " — "
        public const string Dot = " \u00B7 ";      // " · "

        public const string ClearLine = "Clear \u2014 nobody is looking";
        public const string InvestigatingLine = "Investigating \u2014 troopers are watching";
        public const string UnderArrestLine = "Under Arrest";
        public const string WantedLine = "WANTED \u2014 officers chase with tasers";
        public const string WantedDeadOrAliveLine = "WANTED DEAD OR ALIVE \u2014 lethal force";

        public const string FaceSearchPrompt = "Face the search";
        public const string SearchVehiclePrompt = "Search the vehicle";
        public const string RunPrompt = "Run the checkpoint";
        public const string ShovePrompt = "Shove past";
        public const string StrikePrompt = "Strike";

        public const string CooperateKeyLabel = "[E] Cooperate";
        public const string RunKeyLabel = "[R] Run";
        public const string ShoveKeyLabel = "[F] Shove";
        public const string StrikeKeyLabel = "[G] Strike";
        public const string AltKeysLine = "[E] Cooperate \u00B7 [R] Run \u00B7 [F] Shove \u00B7 [G] Strike";

        public const string FriskPassedLine = "Frisk: clean \u2014 on your way.";
        public const string ResistedLine = "You ran \u2014 WANTED.";
        public const string ResistedDeadOrAliveLine = "You ran \u2014 WANTED DEAD OR ALIVE.";
        public const string ShoveOutcomeLine = "You shoved a trooper \u2014 WANTED.";
        public const string LethalOutcomeLine = "Lethal force authorised \u2014 WANTED DEAD OR ALIVE.";

        public const string OutcomePassed = "passed";
        public const string OutcomeCaught = "caught";
        public const string OutcomeResisted = "resisted_wanted";
        public const string StateWanted = "wanted";
        public const string StateWantedDeadOrAlive = "wanted_dead_or_alive";

        public const int PromptMaxChars = 32;
        public const int RowMaxChars = 64;

        /// <summary>HUD state line for an InvestigationStates id ("clear" / "investigating" / "under_arrest" / "wanted" / "wanted_dead_or_alive"); unknown / "" -> the clear line.</summary>
        public static string StateLine(string investigationState)
        {
            switch ((investigationState ?? "").Trim())
            {
                case "investigating": return InvestigatingLine;
                case "under_arrest": return UnderArrestLine;
                case "wanted": return WantedLine;
                case "wanted_dead_or_alive": return WantedDeadOrAliveLine;
                default: return ClearLine;
            }
        }

        /// <summary>Warrant timer row: "WANTED · 12h left" (negative clamps to 0).</summary>
        public static string WantedTimerLine(long ticksLeft)
        {
            long left = ticksLeft < 0 ? 0 : ticksLeft;
            return ClipRow("WANTED" + Dot + left.ToString(CultureInfo.InvariantCulture) + "h left");
        }

        /// <summary>True for the "vehicle" search kind (trimmed, case-insensitive); everything else is a body search.</summary>
        public static bool IsVehicleKind(string kind)
        {
            return string.Equals((kind ?? "").Trim(), "vehicle", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Search prompt (<= 32 chars, pill fits 36 with "[E] "): body -> "Face the search", vehicle ->
        /// "Search the vehicle"; with contraband units the count is appended: "Face the search — 6 units".
        /// </summary>
        public static string FriskPrompt(string kind, int contrabandUnits)
        {
            string prompt = IsVehicleKind(kind) ? SearchVehiclePrompt : FaceSearchPrompt;
            if (contrabandUnits <= 0) return prompt;
            string withCount = prompt + Separator + Units(contrabandUnits);
            return withCount.Length <= PromptMaxChars ? withCount : prompt;
        }

        /// <summary>"1 unit" / "6 units" (negative -> 0 units).</summary>
        public static string Units(int count)
        {
            int n = count < 0 ? 0 : count;
            return n.ToString(CultureInfo.InvariantCulture) + (n == 1 ? " unit" : " units");
        }

        /// <summary>Caught row: "Frisk: 6 units seized · fined $120 · 8h" (fine and jail omitted when 0: "Frisk: 6 units seized").</summary>
        public static string FriskCaughtLine(int seizedUnits, int fine, int jailTicks)
        {
            int units = seizedUnits < 0 ? 0 : seizedUnits;
            string line = "Frisk: " + Units(units) + " seized";
            if (fine > 0) line += Dot + "fined $" + fine.ToString(CultureInfo.InvariantCulture);
            if (jailTicks > 0) line += Dot + jailTicks.ToString(CultureInfo.InvariantCulture) + "h";
            return ClipRow(line);
        }

        /// <summary>Outcome row of a FriskResult: passed / caught / resisted_wanted (newState wanted_dead_or_alive picks the lethal resist line).</summary>
        public static string FriskOutcomeLine(string outcome, int seizedUnits, int fine, int jailTicks, string newState)
        {
            switch ((outcome ?? "").Trim())
            {
                case OutcomePassed: return FriskPassedLine;
                case OutcomeCaught: return FriskCaughtLine(seizedUnits, fine, jailTicks);
                case OutcomeResisted:
                    return string.Equals((newState ?? "").Trim(), StateWantedDeadOrAlive, StringComparison.Ordinal)
                        ? ResistedDeadOrAliveLine
                        : ResistedLine;
                default: return "";
            }
        }

        /// <summary>Row clip: text unchanged when it fits RowMaxChars (64), else cut to 63 chars + "…" (always &lt;= 64).</summary>
        public static string ClipRow(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length <= RowMaxChars) return text ?? "";
            return text.Substring(0, RowMaxChars - 1) + "\u2026";
        }

        /// <summary>Outcome row of TryAssaultOfficer: lethal (or the new state wanted_dead_or_alive) -> "Lethal force authorised — WANTED DEAD OR ALIVE.", else "You shoved a trooper — WANTED.".</summary>
        public static string AssaultOutcomeLine(bool lethal, string newState)
        {
            if (lethal || string.Equals((newState ?? "").Trim(), StateWantedDeadOrAlive, StringComparison.Ordinal)) return LethalOutcomeLine;
            return ShoveOutcomeLine;
        }
    }
}
