using System;
using System.Globalization;

namespace Underlord.UI
{
    /// <summary>
    /// Engine-free copy for the Esc pause menu (UI upgrade). No UnityEngine and no Core types, so
    /// the strings and row rules can be format-checked on their own (Tests/EditMode/
    /// PauseMenuFormatTests.cs + Tools/WarRoomVerifier). PauseMenuUI only renders these; nothing
    /// is hardcoded there. Lives in Scripts/Gameplay/Economy (namespace Underlord.UI, assembly
    /// UL.Gameplay) like the other runtime format helpers so UL.Tests.EditMode can reference it.
    ///
    /// Rows (fixed order): 0 Resume, 1 Save Game, 2 Quit to Title, 3 Quit Game.
    /// Location line: "Day 3 · 14:00 · Ashford" (city omitted when empty).
    /// Save feedback: "Saved · Day 3, 14:00" / "Save failed — &lt;SaveSystem.LastError&gt;".
    /// </summary>
    public static class PauseMenuFormat
    {
        public const string Kicker = "PAUSED";
        public const string Title = "Take a breath.";
        public const string Hint = "[W/S] Select · [Enter] Confirm · [Esc] Resume";
        public const string ResumeLabel = "Resume";
        public const string SaveLabel = "Save Game";
        public const string QuitToTitleLabel = "Quit to Title";
        public const string QuitGameLabel = "Quit Game";

        public const int ResumeIndex = 0;
        public const int SaveIndex = 1;
        public const int QuitToTitleIndex = 2;
        public const int QuitGameIndex = 3;
        public const int RowCount = 4;

        private static readonly string[] RowLabels = { ResumeLabel, SaveLabel, QuitToTitleLabel, QuitGameLabel };

        /// <summary>Row label for index 0..3 ("Resume", "Save Game", "Quit to Title", "Quit Game"); "" out of range.</summary>
        public static string RowLabel(int index)
        {
            if (index < 0 || index >= RowLabels.Length) return "";
            return RowLabels[index];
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
