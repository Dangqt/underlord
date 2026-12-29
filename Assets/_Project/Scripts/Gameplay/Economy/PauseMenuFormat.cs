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
    /// Controls legend: ControlsLine1 / ControlsLine2 / ControlsLegend (two muted 17 px lines in PAUSE_Controls).
    /// </summary>
    public static class PauseMenuFormat
    {
        public const string Kicker = "PAUSED";
        public const string Title = "Take a breath.";
        public const string Hint = "[W/S] select · [Enter] confirm · [Esc] resume";

        // Compact in-game controls legend (PAUSE_Controls, two 17 px muted lines under the hint area).
        // Every key here exists in code: E Interact (PlayerControls "Interact"); Tab phone
        // (PhoneController.toggleKey); M map (WorldMapController.toggleKey); R War Room
        // (WarRoomUI.toggleKey); J Charter Board (CharterBoardHotkey.openKey); O Contacts & Web
        // (ContactsDossierHotkey.openKey); K Property & Handler Clipboard (StaffClipboardHotkey.openKey);
        // V The Reading (ReadingHotkey.toggleKey); I Inventory ("DUFFEL BAG", InventoryHotkey.toggleKey);
        // at the still hold X pour (MixStationInput "Pour" held) / tap S shake (MixStationInput
        // "Shake" press: begin, then lock). Esc pause/resume is on the pause Hint line above and
        // PAUSE_Controls stays two lines: [I] Bag (the screen title is "DUFFEL BAG") and dropping
        // the redundant "[Esc] Pause" token made room for it. Each line is <= 80 chars (75 / 79;
        // Arial 17 regular inside the 640 px PAUSE_Controls box on the 760 px PAUSE_Frame).
        public const string ControlsLine1 = "[E] Interact · [I] Bag · [Tab] Phone · [M] Map · [R] War Room · [J] Charter";
        public const string ControlsLine2 = "[O] Contacts · [K] Clipboard · [V] Reading · Still: hold [X] pour, tap [S] shake";
        /// <summary>Both legend lines joined by a newline (what PAUSE_Controls renders).</summary>
        public const string ControlsLegend = ControlsLine1 + "\n" + ControlsLine2;
        /// <summary>Max chars per legend line (fit budget for the 640 px box at 17 px).</summary>
        public const int ControlsMaxLineChars = 80;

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
