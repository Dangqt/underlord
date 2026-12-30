using System;
using System.Globalization;

namespace Underlord.UI
{
    /// <summary>
    /// Engine-free copy for the title screen main menu (T-063, UI upgrade, Phase 1). Lives in
    /// Scripts/Gameplay/Economy (namespace Underlord.UI, UL.Gameplay) so UL.Tests.EditMode can
    /// reference it (moved from Scripts/UI/ in Phase 1; TitleScreenUI in UL.UI still uses it). No
    /// UnityEngine and no Core types, so the strings and row rules can be format-checked on their
    /// own (Tests/EditMode/TitleFormatTests.cs + Tools/WarRoomVerifier). TitleScreenUI only
    /// renders these; nothing is hardcoded there.
    ///
    /// Rows (fixed order, 5):
    ///   0 Continue  ("CONTINUE",  id title_continue)  — muted when no save exists
    ///   1 New Game  ("NEW GAME",  id title_new_game)
    ///   2 Load      ("LOAD",      id title_load)
    ///   3 Settings  ("SETTINGS",  id title_settings)
    ///   4 Quit      ("QUIT",      id title_quit)
    ///
    /// Wordmark copy is unchanged: UNDERLORD / A HEARTLAND CRIME STORY / THE RETURN + hook.
    /// Legacy member names from the first passes (NewGame, EnterAshford, Continue, Quit, Hint,
    /// HintButtonsOnly, Credit, HasSaveLabel, HintFor) are kept; Hint now reads
    /// "[W/S] select · [Enter] confirm · [C] credits · [Esc] quit" (HintButtonsOnly keeps the same value for
    /// source compatibility — the title is a menu now, there is no any-key dismiss).
    /// </summary>
    public static class TitleFormat
    {
        /// <summary>Wordmark. Shown only when the background art has no painted title (the Ashford dusk key art has none).</summary>
        public const string Title = "UNDERLORD";

        /// <summary>Kicker above the wordmark: what kind of story this is.</summary>
        public const string Kicker = "A HEARTLAND CRIME STORY";

        /// <summary>Subtitle under the wordmark.</summary>
        public const string Subtitle = "THE RETURN";

        /// <summary>One-line hook under the subtitle.</summary>
        public const string Tagline = "Twenty years gone. The corridor is still for sale.";

        /// <summary>Display form of the subtitle + hook: one line each, so the wrapped Text breaks at the line break.</summary>
        public const string TaglineLines = "THE RETURN\nTwenty years gone. The corridor is still for sale.";

        // ------------------------------------------------------------------ rows

        public const string ContinueLabel = "CONTINUE";
        public const string NewGameLabel = "NEW GAME";
        public const string LoadLabel = "LOAD";
        public const string SettingsLabel = "SETTINGS";
        public const string QuitLabel = "QUIT";

        public const int ContinueIndex = 0;
        public const int NewGameIndex = 1;
        public const int LoadIndex = 2;
        public const int SettingsIndex = 3;
        public const int QuitIndex = 4;

        public const string ContinueRowId = "title_continue";
        public const string NewGameRowId = "title_new_game";
        public const string LoadRowId = "title_load";
        public const string SettingsRowId = "title_settings";
        public const string QuitRowId = "title_quit";

        // Legacy member names (same values as before / the row labels above).
        public const string NewGame = "NEW GAME";
        public const string EnterAshford = "NEW GAME";
        public const string Continue = "CONTINUE";
        public const string Quit = "QUIT";
        public const string Load = "LOAD";
        public const string Settings = "SETTINGS";

        private static readonly string[] RowLabels = { ContinueLabel, NewGameLabel, LoadLabel, SettingsLabel, QuitLabel };
        private static readonly string[] RowIds = { ContinueRowId, NewGameRowId, LoadRowId, SettingsRowId, QuitRowId };

        /// <summary>Number of title menu rows, derived from the label table (5).</summary>
        public static int RowCount { get { return RowLabels.Length; } }

        /// <summary>Runtime row node name ("TITLE_Row_1" .. "TITLE_Row_5"); "" out of range.</summary>
        public const string RowNodePrefix = "TITLE_Row_";
        /// <summary>Runtime feedback node name under the title panel.</summary>
        public const string FeedbackNodeName = "TITLE_Feedback";

        // ------------------------------------------------------------------ copy

        /// <summary>Bottom hint for the title menu (Esc still quits).</summary>
        public const string Hint = "[W/S] select · [Enter] confirm · [C] credits · [Esc] quit";
        /// <summary>Key legend for the Credits shortcut on the title ([C], T-52 credits addendum).</summary>
        public const string CreditsKeyLabel = "[C] credits";

        /// <summary>Legacy member (same value as Hint — the title is a menu now, there is no any-key dismiss).</summary>
        public const string HintButtonsOnly = "[W/S] select · [Enter] confirm · [C] credits · [Esc] quit";

        /// <summary>Small credit line under the menu.</summary>
        public const string Credit = "UNDERLORD · v3.3 · a Heartland story";

        /// <summary>Muted feedback for Continue / Load when no save exists.</summary>
        public const string NoSavesLine = "No saves yet.";

        /// <summary>Muted feedback for Settings when no SettingsHandler is wired.</summary>
        public const string SettingsUnavailableLine = "Settings unavailable.";

        /// <summary>Muted feedback for Load when saves exist but no LoadHandler is wired.</summary>
        public const string LoadUnavailableLine = "Load unavailable.";

        // ------------------------------------------------------------------ row helpers

        /// <summary>Row label for index 0..4 ("CONTINUE", "NEW GAME", "LOAD", "SETTINGS", "QUIT"); "" out of range.</summary>
        public static string RowLabel(int index)
        {
            if (index < 0 || index >= RowLabels.Length) return "";
            return RowLabels[index];
        }

        /// <summary>Row id for index 0..4 ("title_continue", "title_new_game", "title_load", "title_settings", "title_quit"); "" out of range.</summary>
        public static string RowId(int index)
        {
            if (index < 0 || index >= RowIds.Length) return "";
            return RowIds[index];
        }

        /// <summary>Runtime row pill node name ("TITLE_Row_1" .. "TITLE_Row_5"); "" out of range.</summary>
        public static string RowNodeName(int index)
        {
            if (index < 0 || index >= RowLabels.Length) return "";
            return RowNodePrefix + (index + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>Runtime row label node name ("TITLE_Row_1_Label" ..); "" out of range.</summary>
        public static string RowLabelNodeName(int index)
        {
            if (index < 0 || index >= RowLabels.Length) return "";
            return RowNodePrefix + (index + 1).ToString(System.Globalization.CultureInfo.InvariantCulture) + "_Label";
        }

        /// <summary>Row text: "&gt; CONTINUE" when selected, "CONTINUE" otherwise; "" out of range.</summary>
        public static string RowLine(int index, bool selected)
        {
            string label = RowLabel(index);
            if (label.Length == 0) return "";
            return (selected ? "> " : "") + label;
        }

        /// <summary>True when the row can act: Continue needs a save; every other row is always enabled; out of range false.</summary>
        public static bool RowEnabled(int index, bool hasSave)
        {
            if (index < 0 || index >= RowLabels.Length) return false;
            if (index == ContinueIndex) return hasSave;
            return true;
        }

        /// <summary>
        /// Visual tone of a title row: Disabled (Continue without a save), Selected (the highlighted
        /// row), Primary (Continue / New Game, amber), Normal (Load / Settings / Quit, panel-2).
        /// </summary>
        public static TitleRowTone ToneOf(int index, bool selected, bool hasSave)
        {
            if (index < 0 || index >= RowLabels.Length) return TitleRowTone.Normal;
            if (!RowEnabled(index, hasSave)) return TitleRowTone.Disabled;
            if (selected) return TitleRowTone.Selected;
            if (index == ContinueIndex || index == NewGameIndex) return TitleRowTone.Primary;
            return TitleRowTone.Normal;
        }

        /// <summary>Muted availability line: "No saves yet." when no save exists, else "".</summary>
        public static string AvailabilityLine(bool hasSave)
        {
            return hasSave ? "" : NoSavesLine;
        }

        /// <summary>"Load failed — &lt;error&gt;" ("unknown error" when the error text is empty).</summary>
        public static string LoadFailedLine(string lastError)
        {
            string error = lastError == null ? "" : lastError.Trim();
            return "Load failed — " + (error.Length > 0 ? error : "unknown error");
        }

        /// <summary>Selection wrap: current + delta wrapped into 0..count-1 (0 when count &lt;= 0).</summary>
        public static int NextIndex(int current, int delta, int count)
        {
            if (count <= 0) return 0;
            int m = (current + delta) % count;
            return m < 0 ? m + count : m;
        }

        // ------------------------------------------------------------------ main-menu overhaul copy (additive)
        // Resume card ("LAST PLAYED") + per-row disabled reasons for the restyled title screen
        // (docs/design/title-character-select-overhaul.md section 4.2). Every member above stays
        // byte-identical; these are new pure copy helpers only.

        /// <summary>Resume card kicker (top-left of the card).</summary>
        public const string ResumeKicker = "LAST PLAYED";

        /// <summary>Resume card mini call-to-action (same action as the CONTINUE row).</summary>
        public const string ResumeContinueLabel = "▶ CONTINUE — Enter";

        /// <summary>Resume card placeholder copy when no readable save exists (the card itself is hidden then).</summary>
        public const string ResumeNoSave = "No journey in progress yet.";

        /// <summary>Dash between character and family on the resume card ("Darlene · O'Kane").</summary>
        public const string ResumeDot = " · ";

        /// <summary>Wallet suffix on the resume card ("$4,280 clean").</summary>
        public const string ResumeCleanSuffix = " clean";

        /// <summary>Resume card headline: "DAY 12 · LEVEL 4" (negative inputs clamp to 0, invariant digits).</summary>
        public static string ResumeLine(int day, int level)
        {
            int d = day < 0 ? 0 : day;
            int l = level < 0 ? 0 : level;
            return "DAY " + d.ToString(CultureInfo.InvariantCulture) + ResumeDot + "LEVEL " + l.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Resume card character line: "Darlene · O'Kane" (trimmed; empty parts are skipped, both empty -> "").</summary>
        public static string ResumeCharacterLine(string characterName, string familyName)
        {
            string name = characterName == null ? "" : characterName.Trim();
            string family = familyName == null ? "" : familyName.Trim();
            if (name.Length == 0) return family;
            if (family.Length == 0) return name;
            return name + ResumeDot + family;
        }

        /// <summary>Resume card wallet: "$4,280 clean" (thousands separators, invariant; negative "-$12 clean").</summary>
        public static string ResumeWallet(int cleanCash)
        {
            long abs = cleanCash < 0 ? -(long)cleanCash : cleanCash;
            string sign = cleanCash < 0 ? "-" : "";
            return sign + "$" + abs.ToString("N0", CultureInfo.InvariantCulture) + ResumeCleanSuffix;
        }

        /// <summary>Resume card city + wallet line: "Ashford · $4,280 clean" (empty city -> just the wallet).</summary>
        public static string ResumeCityCashLine(string cityName, int cleanCash)
        {
            string wallet = ResumeWallet(cleanCash);
            string city = cityName == null ? "" : cityName.Trim();
            return city.Length == 0 ? wallet : city + ResumeDot + wallet;
        }

        /// <summary>
        /// Muted reason shown at the right of a visually disabled menu row ("" = row is enabled):
        ///   Continue  — "No saves yet." when no save exists;
        ///   Load      — "No saves yet." when no save exists, else "Load unavailable." when no LoadHandler is wired;
        ///   Settings  — "Settings unavailable." when no SettingsHandler is wired;
        ///   New Game / Quit / out of range — "".
        /// The row is still selectable and still answers with its usual feedback line on confirm.
        /// </summary>
        public static string MenuDisabledReason(int index, bool hasSave, bool loadAvailable, bool settingsAvailable)
        {
            if (index == ContinueIndex) return hasSave ? "" : NoSavesLine;
            if (index == LoadIndex)
            {
                if (!hasSave) return NoSavesLine;
                return loadAvailable ? "" : LoadUnavailableLine;
            }
            if (index == SettingsIndex) return settingsAvailable ? "" : SettingsUnavailableLine;
            return "";
        }

        /// <summary>True when the row shows the muted disabled treatment (non-empty MenuDisabledReason).</summary>
        public static bool RowDisabled(int index, bool hasSave, bool loadAvailable, bool settingsAvailable)
        {
            return MenuDisabledReason(index, hasSave, loadAvailable, settingsAvailable).Length > 0;
        }

        // ------------------------------------------------------------------ legacy helpers

        /// <summary>Legacy: "CONTINUE" when a save exists, otherwise "NEW GAME".</summary>
        public static string HasSaveLabel(bool hasSave)
        {
            return hasSave ? ContinueLabel : NewGameLabel;
        }

        /// <summary>Legacy: hint line (the title is a menu now, so both modes read the same hint).</summary>
        public static string HintFor(bool dismissOnAnyKey)
        {
            return Hint;
        }
    }

    /// <summary>Visual tone of a title menu row (maps to UiKit colours in TitleScreenUI).</summary>
    public enum TitleRowTone
    {
        Primary = 0,
        Normal = 1,
        Selected = 2,
        Disabled = 3
    }
}
