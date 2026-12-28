using System;
using System.Globalization;
using Underlord.Core;

namespace Underlord.UI
{
    /// <summary>
    /// Pure, engine-free text helpers for the Win/Lose (run outcome) screen (no UnityEngine
    /// types). Titles, reasons and stats are plain text so the outcome is never colour-only;
    /// money formatting is PhoneFormat.CashLine (invariant culture) and Core supplies
    /// RunOutcomes.Won / RunOutcomes.Lost and the reason strings.
    /// </summary>
    public static class OutcomeFormat
    {
        public const string TitleWon = "YOU WON";
        public const string TitleLost = "GAME OVER";
        public const string FallbackWinReason = "The tribute is paid.";
        public const string FallbackLossReason = "The run is over.";
        public const string NewGameLabel = "New game";
        public const string QuitLabel = "Quit";
        public const string Hint = "[N] New game";
        public const string Separator = " \u00B7 ";

        /// <summary>"YOU WON" / "GAME OVER"; "" while InProgress or unknown.</summary>
        public static string Title(string outcome)
        {
            if (outcome == RunOutcomes.Won) return TitleWon;
            if (outcome == RunOutcomes.Lost) return TitleLost;
            return "";
        }

        /// <summary>Trimmed Core reason; falls back to a short line when the reason is empty. "" while InProgress.</summary>
        public static string ReasonLine(string outcome, string reason)
        {
            if (outcome != RunOutcomes.Won && outcome != RunOutcomes.Lost) return "";
            string text = reason == null ? "" : reason.Trim();
            if (text.Length > 0) return text;
            return outcome == RunOutcomes.Won ? FallbackWinReason : FallbackLossReason;
        }

        /// <summary>"Days survived: 7" (day clamped to at least 1).</summary>
        public static string DaysLine(int day)
        {
            if (day < 1) day = 1;
            return "Days survived: " + day.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>"Clean $50 · Dirty $0" (PhoneFormat.CashLine).</summary>
        public static string TotalsLine(int cleanCash, int dirtyCash)
        {
            return PhoneFormat.CashLine(cleanCash, dirtyCash);
        }

        /// <summary>"Tributes paid: 1 · Cities taken: 0 · Strikes: 0" (negative inputs clamp to 0).</summary>
        public static string LedgerLine(int tributesPaid, int citiesTaken, int strikes)
        {
            if (tributesPaid < 0) tributesPaid = 0;
            if (citiesTaken < 0) citiesTaken = 0;
            if (strikes < 0) strikes = 0;
            return "Tributes paid: " + tributesPaid.ToString(CultureInfo.InvariantCulture)
                + Separator + "Cities taken: " + citiesTaken.ToString(CultureInfo.InvariantCulture)
                + Separator + "Strikes: " + strikes.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Three-line stats block for RUNOUTCOME_Stats: days, final cash, tribute/city/strike ledger.</summary>
        public static string StatsText(int day, int cleanCash, int dirtyCash, int tributesPaid, int citiesTaken, int strikes)
        {
            return DaysLine(day) + "\n" + TotalsLine(cleanCash, dirtyCash) + "\n" + LedgerLine(tributesPaid, citiesTaken, strikes);
        }
    }
}
