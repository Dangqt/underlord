using System;
using System.Globalization;

namespace Underlord.UI
{
    /// <summary>
    /// Engine-free copy for the Esc pause menu (UI-upgrade pass, extended to six rows for the
    /// four-phase UI). No UnityEngine and no Core types, so the strings and row rules can be
    /// format-checked on their own (Tests/EditMode/PauseMenuFormatTests.cs + Tools/WarRoomVerifier).
    /// PauseMenuUI only renders these; nothing is hardcoded there. Lives in
    /// Scripts/Gameplay/Economy (namespace Underlord.UI, assembly UL.Gameplay) like the other
    /// runtime format helpers so UL.Tests.EditMode can reference it.
    ///
    /// Rows (fixed order, 6):
    ///   0 Resume               ("pause_resume")
    ///   1 Save Game            ("pause_save")
    ///   2 Load Game            ("pause_load")
    ///   3 Settings             ("pause_settings")
    ///   4 Return to Main Menu  ("pause_main_menu")
    ///   5 Quit                 ("pause_quit")
    /// Location line: "Day 3 · 14:00 · Ashford" (city omitted when empty).
    /// Save feedback: "Saved · Day 3, 14:00" / "Save failed — &lt;SaveSystem.LastError&gt;".
    /// Unwired-row feedback (muted): "No saves yet." (Load Game) / "Settings unavailable." (Settings).
    /// Controls legend (AAA Wave 5): a sectioned two-column legend — PAUSE_Controls_Headers (amber
    /// bold section headers: MOVEMENT / INTERACT / MENUS / SCREENS / EXTRAS) beside PAUSE_Controls
    /// (muted key rows), five aligned lines each. Pure helpers: LegendRowAt / LegendLineAt /
    /// LegendSections / LegendHeaders / LegendEntries, with LegendRow structs and fit budgets.
    /// </summary>
    public static class PauseMenuFormat
    {
        public const string Kicker = "PAUSED";
        public const string Title = "Take a breath.";
        public const string Hint = "[W/S] select · [Enter] confirm · [Esc] resume";

        // Sectioned in-game controls legend (PAUSE_Controls_Headers + PAUSE_Controls, two aligned
        // columns). Every key here exists in code: [WASD] Move is the PlayerControls "Move" action
        // (W/A/S/D + arrows, Settings/Input/PlayerControls.inputactions); [Shift] Sprint is
        // "Sprint" (leftShift); [E] Interact is "Interact"; [I] Bag is InventoryHotkey.toggleKey
        // (the screen title is "DUFFEL BAG"); [Tab] Phone is PhoneController.toggleKey; [M] Map is
        // WorldMapController.toggleKey; [R] War Room is WarRoomUI.toggleKey; [J] Charter is
        // CharterBoardHotkey.openKey; [O] Contacts is ContactsDossierHotkey.openKey; [K]
        // Clipboard is StaffClipboardHotkey.openKey; [V] Reading is ReadingHotkey.toggleKey; [Esc]
        // Pause opens/closes the pause menu (PauseMenuUI); at the still hold [X] pour (Pour,
        // held) / tap [S] shake (Shake, press: begin, then lock). Esc resume also stays on the
        // pause Hint line above. Reading order is stable: Movement → Interact → Menus → Screens →
        // Extras. Layout fit (Arial 16 at the 760 px PAUSE_Frame): header column 100 px (widest
        // "MOVEMENT" 92.5 px), entries column 420 px (widest row "[Esc] Pause · Still: hold [X]
        // pour, tap [S] shake" 326.7 px), 5 lines at lineSpacing 1.1 ≈ 101 px inside a 108 px box.
        public const int LegendSectionCount = 5;
        public const int LegendMaxLineChars = 64;
        public const int LegendMaxEntryChars = 52;

        public const string LegendMovementHeader = "MOVEMENT";
        public const string LegendMovementRow = "[WASD] Move · [Shift] Sprint";
        public const string LegendInteractHeader = "INTERACT";
        public const string LegendInteractRow = "[E] Interact · [I] Bag · [Tab] Phone";
        public const string LegendMenusHeader = "MENUS";
        public const string LegendMenusRow = "[M] Map · [R] War Room · [J] Charter";
        public const string LegendScreensHeader = "SCREENS";
        public const string LegendScreensRow = "[O] Contacts · [K] Clipboard · [V] Reading";
        public const string LegendExtrasHeader = "EXTRAS";
        public const string LegendExtrasRow = "[Esc] Pause · Still: hold [X] pour, tap [S] shake";

        /// <summary>Header column text (5 lines, what PAUSE_Controls_Headers renders).</summary>
        public const string LegendHeaders = LegendMovementHeader + "\n" + LegendInteractHeader + "\n" + LegendMenusHeader + "\n" + LegendScreensHeader + "\n" + LegendExtrasHeader;
        /// <summary>Entries column text (5 lines, what PAUSE_Controls renders).</summary>
        public const string LegendEntries = LegendMovementRow + "\n" + LegendInteractRow + "\n" + LegendMenusRow + "\n" + LegendScreensRow + "\n" + LegendExtrasRow;
        /// <summary>Combined single-column legend: each line is "HEADER  row" joined by newlines.</summary>
        public const string ControlsLegend = LegendMovementHeader + "  " + LegendMovementRow + "\n"
            + LegendInteractHeader + "  " + LegendInteractRow + "\n"
            + LegendMenusHeader + "  " + LegendMenusRow + "\n"
            + LegendScreensHeader + "  " + LegendScreensRow + "\n"
            + LegendExtrasHeader + "  " + LegendExtrasRow;

        private static readonly string[] LegendHeaderTable =
        {
            LegendMovementHeader, LegendInteractHeader, LegendMenusHeader, LegendScreensHeader, LegendExtrasHeader
        };
        private static readonly string[] LegendRowTable =
        {
            LegendMovementRow, LegendInteractRow, LegendMenusRow, LegendScreensRow, LegendExtrasRow
        };

        /// <summary>One legend section: the header (e.g. "MOVEMENT") and its key row ("[WASD] Move · [Shift] Sprint").</summary>
        public struct LegendRow
        {
            public string Header;
            public string Keys;

            public LegendRow(string header, string keys)
            {
                Header = header ?? "";
                Keys = keys ?? "";
            }
        }

        /// <summary>Section at index 0..4 (Movement, Interact, Menus, Screens, Extras); empty out of range.</summary>
        public static LegendRow LegendRowAt(int index)
        {
            if (index < 0 || index >= LegendSectionCount) return new LegendRow("", "");
            return new LegendRow(LegendHeaderTable[index], LegendRowTable[index]);
        }

        /// <summary>Section header at index 0..4 ("MOVEMENT" .. "EXTRAS"); "" out of range.</summary>
        public static string LegendHeaderAt(int index)
        {
            if (index < 0 || index >= LegendSectionCount) return "";
            return LegendHeaderTable[index];
        }

        /// <summary>Section key row at index 0..4; "" out of range.</summary>
        public static string LegendRowTextAt(int index)
        {
            if (index < 0 || index >= LegendSectionCount) return "";
            return LegendRowTable[index];
        }

        /// <summary>Single legend line for a section: "MOVEMENT  [WASD] Move · [Shift] Sprint"; "" out of range.</summary>
        public static string LegendLineAt(int index)
        {
            if (index < 0 || index >= LegendSectionCount) return "";
            return LegendHeaderTable[index] + "  " + LegendRowTable[index];
        }

        /// <summary>All five legend lines joined by newlines (same text as ControlsLegend).</summary>
        public static string LegendSections()
        {
            string text = "";
            for (int i = 0; i < LegendSectionCount; i++)
            {
                if (i > 0) text += "\n";
                text += LegendLineAt(i);
            }
            return text;
        }

        public const string ResumeLabel = "Resume";
        public const string SaveLabel = "Save Game";
        public const string LoadLabel = "Load Game";
        public const string SettingsLabel = "Settings";
        /// <summary>Row 4 label ("Return to Main Menu"; the constant keeps its original name).</summary>
        public const string QuitToTitleLabel = "Return to Main Menu";
        /// <summary>Row 5 label ("Quit"; the constant keeps its original name).</summary>
        public const string QuitGameLabel = "Quit";

        public const int ResumeIndex = 0;
        public const int SaveIndex = 1;
        public const int LoadIndex = 2;
        public const int SettingsIndex = 3;
        public const int QuitToTitleIndex = 4;
        public const int QuitGameIndex = 5;

        public const string ResumeRowId = "pause_resume";
        public const string SaveRowId = "pause_save";
        public const string LoadRowId = "pause_load";
        public const string SettingsRowId = "pause_settings";
        public const string MainMenuRowId = "pause_main_menu";
        public const string QuitRowId = "pause_quit";

        /// <summary>T-56: confirm popup copy before Quit Game (desktop quit).</summary>
        public const string QuitGameConfirmTitle = "Quit to desktop?";
        public const string QuitGameConfirmMessage = "Unsaved progress since your last save will be lost.";
        public const string QuitGameConfirmLabel = "Quit";
        /// <summary>Muted feedback for Load Game when no LoadHandler is wired.</summary>
        public const string NoSavesLine = "No saves yet.";
        /// <summary>Muted feedback for Settings when no SettingsHandler is wired.</summary>
        public const string SettingsUnavailableLine = "Settings unavailable.";

        private static readonly string[] RowLabels = { ResumeLabel, SaveLabel, LoadLabel, SettingsLabel, QuitToTitleLabel, QuitGameLabel };
        private static readonly string[] RowIds = { ResumeRowId, SaveRowId, LoadRowId, SettingsRowId, MainMenuRowId, QuitRowId };

        /// <summary>Number of pause rows, derived from the label table (6).</summary>
        public static int RowCount { get { return RowLabels.Length; } }

        /// <summary>Row label for index 0..5 ("Resume", "Save Game", "Load Game", "Settings", "Return to Main Menu", "Quit"); "" out of range.</summary>
        public static string RowLabel(int index)
        {
            if (index < 0 || index >= RowLabels.Length) return "";
            return RowLabels[index];
        }

        /// <summary>Row id for index 0..5 ("pause_resume", "pause_save", "pause_load", "pause_settings", "pause_main_menu", "pause_quit"); "" out of range.</summary>
        public static string RowId(int index)
        {
            if (index < 0 || index >= RowIds.Length) return "";
            return RowIds[index];
        }

        /// <summary>24-hour clock text: "07:00" .. "23:00" (hours wrap mod 24, clamped from below).</summary>
        public static string HourText(int hour)
        {
            int h = ((hour % 24) + 24) % 24;
            return h.ToString("00", CultureInfo.InvariantCulture) + ":00";
        }

        /// <summary>"Day 3 · 14:00 · Ashford" (the city is dropped when empty: "Day 3 · 14:00").</summary>
        public static string LocationLine(int day, int hour, string cityName)
        {
            string line = "Day " + DayText(day) + " · " + HourText(hour);
            string city = Clean(cityName);
            if (city.Length > 0) line += " · " + city;
            return line;
        }

        /// <summary>"Saved · Day 3, 14:00".</summary>
        public static string SavedLine(int day, int hour)
        {
            return "Saved · Day " + DayText(day) + ", " + HourText(hour);
        }

        /// <summary>"Save failed — &lt;error&gt;" ("unknown error" when the error text is empty).</summary>
        public static string SaveFailedLine(string lastError)
        {
            string error = Clean(lastError);
            return "Save failed — " + (error.Length > 0 ? error : "unknown error");
        }

        /// <summary>Selection wrap: current + delta wrapped into 0..count-1 (0 when count &lt;= 0).</summary>
        public static int NextIndex(int current, int delta, int count)
        {
            if (count <= 0) return 0;
            int m = (current + delta) % count;
            return m < 0 ? m + count : m;
        }

        private static string DayText(int day)
        {
            return (day < 1 ? 1 : day).ToString(CultureInfo.InvariantCulture);
        }

        private static string Clean(string value)
        {
            return string.IsNullOrEmpty(value) ? "" : value.Trim();
        }
    }
}
