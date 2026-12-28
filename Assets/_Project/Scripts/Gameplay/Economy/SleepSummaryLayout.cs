using System;
using System.Collections.Generic;
using System.Globalization;
using Underlord.Core;

namespace Underlord.UI
{
    /// <summary>One body line of the Sleep / End-of-Day Summary panel (pure view-model, no UnityEngine).</summary>
    public sealed class SleepSummaryLine
    {
        /// <summary>Display text, at most SleepSummaryFormat.MaxLineLength (64) characters.</summary>
        public string Text = "";
        /// <summary>Line kind: "sale" | "noSales" | "salesTotal" | "schemes" | "income" | "expenses" | "laundered" | "net" | "respect" | "heat" | "tribute" | "autosave" | "overflow".</summary>
        public string Kind = "";
        /// <summary>Colour token: "cream" (#F5F1E6) | "muted" (#BEC8D8) | "amber" (#FFD27A) | "red" (#FF9A8C) | "green" (#9AD6A0).</summary>
        public string Tint = "";
        /// <summary>True for the autosaved line: the renderer draws a green check before the text (Autosaved (autosave)).</summary>
        public bool Mark;
        /// <summary>0 = left (or single) column, 1 = right column.</summary>
        public int Column;
        /// <summary>0-based row inside the column (y = BodyTop + Row × LinePitch from the top of the panel).</summary>
        public int Row;
    }

    /// <summary>Layout of one Sleep / End-of-Day Summary panel (pure data; rendered by SleepSummaryUI).</summary>
    public sealed class SleepLayout
    {
        public string Kicker = SleepSummaryLayout.Kicker;
        public string Title = "";
        public string Room = "";
        public string Hint = SleepSummaryFormat.Hint;
        public string WakeLabel = SleepSummaryLayout.WakeLabel;
        /// <summary>True when the body was split into two columns (Sales / schemes left, money moved / net / respect / heat / tribute / autosave right).</summary>
        public bool TwoColumns;
        public List<SleepSummaryLine> Left = new List<SleepSummaryLine>();
        public List<SleepSummaryLine> Right = new List<SleepSummaryLine>();
        public int LineCount { get { return Left.Count + Right.Count; } }
    }

    /// <summary>
    /// Pure, engine-free layout for the Sleep / End-of-Day Summary screen (SleepSummaryUI). Turns a
    /// Wave G SleepSummary into the panel copy + the body lines with their tints and columns:
    ///
    ///   Kicker  "END OF DAY"
    ///   Title   SleepSummaryFormat.Title(day)        "Day 3 — Sleep Summary"
    ///   Room    SleepSummaryFormat.RoomLine(city, h) "Motel Room 14 · Ashford · 07:00"
    ///   Hint    "[Enter] Wake Up"                    (footer hint)
    ///   Wake    "Wake Up"                             (amber button)
    ///
    /// Body lines are the SleepSummaryFormat lines between the room line and the hint (same order,
    /// same text, each clamped to MaxLineLength = 64): sale rows (cream), "No sales today" (muted),
    /// "Sales total: …" (cream), "Scheme breakdown: …" (muted), "Income: …" (cream), "Expenses: …"
    /// (cream), "Laundered: …" (muted, only when > 0), "Net: …" (amber when netChange >= 0, else red),
    /// "Respect …" (cream), "Heat …" (cream), tribute (amber when a weekly bill is due, green when
    /// paid this week, muted otherwise), autosave: "Autosaved (autosave)" green + check mark, or
    /// "Autosave failed — save manually." (red) when autosaveError is set, or "Not autosaved" (muted).
    ///
    /// Columns: up to MaxLinesPerColumn (20) lines at LinePitch (26 px) fit the 860 × 720 panel in one
    /// column (x = BodyLeft 24, width ColumnWidthSingle 812). More than 20 lines split into two
    /// columns of 20 (left = sales block, right = everything after; x = 24 / 440, width 396, gap 20).
    /// A column that would exceed 20 lines keeps its first 19 and ends with "… +N more" (muted).
    ///
    /// Null summary -> null layout (SleepSummaryUI does not open).
    /// </summary>
    public static class SleepSummaryLayout
    {
        // ------------------------------------------------------------------ geometry (px, 1920×1080 reference)

        public const int PanelWidth = 860;
        public const int PanelHeight = 720;
        public const float LinePitch = 26f;
        public const int LineFontSize = 20;
        public const float BodyTop = 118f;                       // first body row, from the panel top
        public const float BodyLeft = 24f;
        public const float ColumnGap = 20f;
        public const float ColumnWidthSingle = PanelWidth - 2f * BodyLeft;            // 812
        public const float ColumnWidth = (ColumnWidthSingle - ColumnGap) * 0.5f;      // 396
        public const float ColumnRightX = BodyLeft + ColumnWidth + ColumnGap;         // 440
        public const int MaxLinesPerColumn = 20;
        public const int MaxLinesSingleColumn = 20;
        /// <summary>Panel y (from the top) where the footer band starts: BodyTop + 20 × 26 = 638 (82 px below it for the hint + Wake Up button).</summary>
        public const float FooterTop = BodyTop + MaxLinesPerColumn * LinePitch;      // 638

        // ------------------------------------------------------------------ copy

        public const string Kicker = "END OF DAY";
        public const string WakeLabel = "Wake Up";
        /// <summary>Autosave line when the autosave slot failed (autosaveError non-empty): "Autosave failed — save manually."</summary>
        public const string AutosaveFailedLine = "Autosave failed \u2014 save manually.";
        /// <summary>Green check drawn before the Autosaved line (U+2713).</summary>
        public const string CheckMark = "\u2713";
        public const string OverflowPrefix = "\u2026 +";
        public const string OverflowSuffix = " more";

        // ------------------------------------------------------------------ line kinds

        public const string KindSale = "sale";
        public const string KindNoSales = "noSales";
        public const string KindSalesTotal = "salesTotal";
        public const string KindSchemes = "schemes";
        public const string KindIncome = "income";
        public const string KindExpenses = "expenses";
        public const string KindLaundered = "laundered";
        public const string KindNet = "net";
        public const string KindRespect = "respect";
        public const string KindHeat = "heat";
        public const string KindTribute = "tribute";
        public const string KindAutosave = "autosave";
        public const string KindOverflow = "overflow";

        // ------------------------------------------------------------------ tints (hexes mirror the UiKit palette)

        public const string TintCream = "cream";   // #F5F1E6 body text
        public const string TintMuted = "muted";   // #BEC8D8 secondary
        public const string TintAmber = "amber";   // #FFD27A net / tribute due / kicker
        public const string TintRed = "red";       // #FF9A8C negative net / autosave failed
        public const string TintGreen = "green";   // #9AD6A0 autosaved / tribute paid

        /// <summary>Hex (#RRGGBB) for a tint token; unknown / null -> "" (the renderer falls back to cream).</summary>
        public static string TintHex(string tint)
        {
            switch (tint)
            {
                case TintCream: return "#F5F1E6";
                case TintMuted: return "#BEC8D8";
                case TintAmber: return "#FFD27A";
                case TintRed: return "#FF9A8C";
                case TintGreen: return "#9AD6A0";
                default: return "";
            }
        }

        // ------------------------------------------------------------------ build

        /// <summary>True for the kinds that belong to the sales block (left column when split).</summary>
        public static bool IsSalesBlockKind(string kind)
        {
            return kind == KindSale || kind == KindNoSales || kind == KindSalesTotal || kind == KindSchemes;
        }

        /// <summary>Null summary -> null (nothing to show). Otherwise the header copy + the laid-out body lines.</summary>
        public static SleepLayout Build(SleepSummary summary)
        {
            if (summary == null) return null;
            SleepLayout layout = new SleepLayout();
            layout.Kicker = Kicker;
            layout.Title = SleepSummaryFormat.Title(summary.day);
            layout.Room = SleepSummaryFormat.RoomLine(summary.cityName, summary.hour);
            layout.Hint = SleepSummaryFormat.Hint;
            layout.WakeLabel = WakeLabel;

            List<SleepSummaryLine> body = BodyLines(summary);
            if (body.Count <= MaxLinesSingleColumn)
            {
                layout.TwoColumns = false;
                FillColumn(body, 0, body.Count, 0, layout.Left);
            }
            else
            {
                int split = 0;
                while (split < body.Count && IsSalesBlockKind(body[split].Kind)) split++;
                if (split <= 0 || split >= body.Count) split = (body.Count + 1) / 2;
                layout.TwoColumns = true;
                FillColumn(body, 0, split, 0, layout.Left);
                FillColumn(body, split, body.Count, 1, layout.Right);
            }
            return layout;
        }

        /// <summary>
        /// The body lines (between the room line and the footer hint), same order and text as
        /// SleepSummaryFormat.Build except the autosave line can be the failure copy, each clamped
        /// to 64 characters. Never mutates the summary; null -> empty list.
        /// </summary>
        public static List<SleepSummaryLine> BodyLines(SleepSummary summary)
        {
            List<SleepSummaryLine> body = new List<SleepSummaryLine>();
            if (summary == null) return body;

            if (summary.salesLines == null || summary.salesLines.Count == 0)
            {
                Add(body, SleepSummaryFormat.NoSalesLine, KindNoSales, TintMuted, false);
            }
            else
            {
                for (int i = 0; i < summary.salesLines.Count; i++)
                {
                    SleepSaleLine sale = summary.salesLines[i];
                    if (sale == null) continue;
                    Add(body, SleepSummaryFormat.SaleLine(sale.productName, sale.units, sale.revenue), KindSale, TintCream, false);
                }
                Add(body, SleepSummaryFormat.SalesTotalLine(summary.salesTotal, summary.salesClean, summary.salesDirty), KindSalesTotal, TintCream, false);
                string schemes = SleepSummaryFormat.SchemeBreakdownLine(summary.schemeLines);
                if (schemes.Length > 0) Add(body, schemes, KindSchemes, TintMuted, false);
            }

            Add(body, SleepSummaryFormat.IncomeLine(summary), KindIncome, TintCream, false);
            Add(body, SleepSummaryFormat.ExpensesLine(summary), KindExpenses, TintCream, false);
            if (summary.laundered > 0) Add(body, SleepSummaryFormat.LaunderedLine(summary.laundered), KindLaundered, TintMuted, false);
            Add(body, SleepSummaryFormat.NetLine(summary), KindNet, summary.netChange >= 0 ? TintAmber : TintRed, false);
            Add(body, SleepSummaryFormat.RespectLine(summary), KindRespect, TintCream, false);
            Add(body, SleepSummaryFormat.HeatLine(summary.heatBefore, summary.heatAfter), KindHeat, TintCream, false);

            string tribute = !string.IsNullOrEmpty(summary.tributeLine)
                ? summary.tributeLine
                : SleepSummaryFormat.TributeLine(summary.tributeDue, summary.tributePaidThisWeek, summary.tributeDueDay, summary.tributeQuota, summary.tributeDaysLeft);
            if (!string.IsNullOrEmpty(tribute))
            {
                string tint = summary.tributePaidThisWeek ? TintGreen : (summary.tributeDue ? TintAmber : TintMuted);
                Add(body, tribute, KindTribute, tint, false);
            }

            if (summary.autosaved)
            {
                Add(body, SleepSummaryFormat.AutosaveLine(true, summary.autosaveSlot), KindAutosave, TintGreen, true);
            }
            else if (!string.IsNullOrEmpty(summary.autosaveError))
            {
                Add(body, AutosaveFailedLine, KindAutosave, TintRed, false);
            }
            else
            {
                Add(body, SleepSummaryFormat.NotAutosavedLine, KindAutosave, TintMuted, false);
            }
            return body;
        }

        private static SleepSummaryLine Add(List<SleepSummaryLine> body, string text, string kind, string tint, bool mark)
        {
            SleepSummaryLine line = new SleepSummaryLine();
            line.Text = SleepSummaryFormat.Clamp(text ?? "");
            line.Kind = kind;
            line.Tint = tint;
            line.Mark = mark;
            body.Add(line);
            return line;
        }

        private static void FillColumn(List<SleepSummaryLine> source, int start, int end, int column, List<SleepSummaryLine> target)
        {
            target.Clear();
            int count = end - start;
            if (count <= 0) return;
            int shown = count;
            bool overflow = count > MaxLinesPerColumn;
            if (overflow) shown = MaxLinesPerColumn - 1;
            for (int i = 0; i < shown; i++)
            {
                SleepSummaryLine line = source[start + i];
                line.Column = column;
                line.Row = i;
                target.Add(line);
            }
            if (overflow)
            {
                SleepSummaryLine more = new SleepSummaryLine();
                more.Text = OverflowPrefix + (count - shown).ToString(CultureInfo.InvariantCulture) + OverflowSuffix;
                more.Kind = KindOverflow;
                more.Tint = TintMuted;
                more.Column = column;
                more.Row = shown;
                target.Add(more);
            }
        }
    }
}
