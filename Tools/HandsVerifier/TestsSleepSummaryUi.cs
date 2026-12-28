using System;
using System.Collections.Generic;
using Underlord.Core;
using Underlord.Gameplay;
using Underlord.UI;

namespace Underlord.HandsVerifier
{
    /// <summary>
    /// Phase 1 Sleep / End-of-Day Summary — the pure layout (SleepSummaryLayout), the real Core
    /// Sleep() summary (GameManager.Sleep → LastSleepSummary, autosave slot, ledger sales) and the
    /// BedInteractable duck-typed hook that opens Underlord.UI.SleepSummaryUI.ShowFor(GameManager)
    /// through reflection (UL.Gameplay cannot reference UL.UI). The real SleepSummaryUI panel
    /// (UiKit uGUI) is NOT compiled here: a stub with the same full type name + static ShowFor
    /// stands in, and the real panel is exercised by the temp UI harness + real-DLL csc.
    /// </summary>
    public static partial class Tests
    {
        public static void RegisterSleepSummary(List<KeyValuePair<string, Action>> l)
        {
            l.Add(T("SleepLayout_PureCopy_SingleColumn_Tints", SleepLayout_PureCopy_SingleColumn_Tints));
            l.Add(T("SleepLayout_TwoColumns_Overflow_Autosave_TributeTints", SleepLayout_TwoColumns_Overflow_Autosave_TributeTints));
            l.Add(T("SleepSummary_RealCore_Sell_Sleep_Autosave_Layout", SleepSummary_RealCore_Sell_Sleep_Autosave_Layout));
            l.Add(T("BedInteractable_Sleep_OpensSummaryStub_NullSafe", BedInteractable_Sleep_OpensSummaryStub_NullSafe));
        }

        private static void NotNull(object value, string message)
        {
            Check.True(value != null, message);
        }

        // ------------------------------------------------------------------ fixture helpers

        private static SleepSummary SampleSummary(int day, string city, int hour)
        {
            SleepSummary s = new SleepSummary();
            s.day = day;
            s.wakeDay = day + 1;
            s.hour = hour;
            s.cityId = "ashford";
            s.cityName = city;
            s.salesLines.Add(new SleepSaleLine { productId = "bourbon", productName = "Bourbon", scheme = Underlord.Core.Minigames.MoneyScheme.Alcohol, schemeName = "Alcohol", units = 12, revenue = 180 });
            s.schemeLines.Add(new SleepSchemeLine { scheme = Underlord.Core.Minigames.MoneyScheme.Alcohol, schemeName = "Alcohol", revenue = 180 });
            s.salesTotal = 180;
            s.salesClean = 120;
            s.salesDirty = 60;
            s.salesUnits = 12;
            s.incomeOther = 25;
            s.incomeInterest = 10;
            s.incomeTotal = 25;
            s.spendWages = 40;
            s.expenseTotal = 40;
            s.laundered = 250;
            s.netChange = 165;
            s.cleanChange = 120;
            s.dirtyChange = 45;
            s.respect = 14;
            s.respectChange = 2;
            s.level = 4;
            s.xp = 980;
            s.xpForNextLevel = 1600;
            s.heatBefore = 31;
            s.heatAfter = 24;
            s.heatDecay = 7;
            s.tributeDue = true;
            s.tributeQuota = 1000;
            s.tributeDueDay = 7;
            s.tributeDaysLeft = 3;
            s.tributeLine = SleepSummaryFormat.TributeLine(true, false, 7, 1000, 3);
            s.autosaved = true;
            s.autosaveSlot = "autosave";
            return s;
        }

        private static void CheckLinesClamped(IList<SleepSummaryLine> lines, string what)
        {
            for (int i = 0; i < lines.Count; i++)
            {
                Check.True(lines[i].Text.Length <= SleepSummaryFormat.MaxLineLength, what + " line " + i + " <= 64 chars (" + lines[i].Text.Length + "): " + lines[i].Text);
            }
        }

        private static string JoinTints(IList<SleepSummaryLine> lines)
        {
            string s = "";
            for (int i = 0; i < lines.Count; i++)
            {
                if (i > 0) s += ",";
                s += lines[i].Kind + ":" + lines[i].Tint;
            }
            return s;
        }

        // ------------------------------------------------------------------ 1. pure layout (single column)

        private static void SleepLayout_PureCopy_SingleColumn_Tints()
        {
            Check.Equal(null, SleepSummaryLayout.Build(null), "null summary -> null layout");
            Check.Equal(0, SleepSummaryLayout.BodyLines(null).Count, "null summary -> no body lines");
            Check.Equal("", SleepSummaryLayout.TintHex("nope"), "unknown tint -> ''");
            Check.Equal("#F5F1E6", SleepSummaryLayout.TintHex(SleepSummaryLayout.TintCream), "cream hex");
            Check.Equal("#BEC8D8", SleepSummaryLayout.TintHex(SleepSummaryLayout.TintMuted), "muted hex");
            Check.Equal("#FFD27A", SleepSummaryLayout.TintHex(SleepSummaryLayout.TintAmber), "amber hex");
            Check.Equal("#FF9A8C", SleepSummaryLayout.TintHex(SleepSummaryLayout.TintRed), "red hex");
            Check.Equal("#9AD6A0", SleepSummaryLayout.TintHex(SleepSummaryLayout.TintGreen), "green hex");
            Check.Equal("END OF DAY", SleepSummaryLayout.Kicker, "kicker copy");
            Check.Equal("Wake Up", SleepSummaryLayout.WakeLabel, "wake button label");
            Check.Equal("[Enter] Wake Up", SleepSummaryFormat.Hint, "hint copy = SleepSummaryFormat.Hint");
            Check.Equal("Autosave failed \u2014 save manually.", SleepSummaryLayout.AutosaveFailedLine, "autosave failure copy");

            // geometry: 860 x 720; 20 lines at 26 px pitch end above the footer band
            Check.Equal(860, SleepSummaryLayout.PanelWidth, "panel width 860");
            Check.Equal(720, SleepSummaryLayout.PanelHeight, "panel height 720");
            Check.Equal(20, SleepSummaryLayout.MaxLinesPerColumn, "20 lines per column");
            Check.Near(26f, SleepSummaryLayout.LinePitch, 1e-6f, "26 px pitch");
            Check.True(SleepSummaryLayout.BodyTop + SleepSummaryLayout.MaxLinesPerColumn * SleepSummaryLayout.LinePitch <= SleepSummaryLayout.PanelHeight, "20 lines fit the panel height");
            Check.Near(812f, SleepSummaryLayout.ColumnWidthSingle, 1e-4f, "single column width 812");
            Check.Near(396f, SleepSummaryLayout.ColumnWidth, 1e-4f, "two-column width 396");
            Check.Near(440f, SleepSummaryLayout.ColumnRightX, 1e-4f, "right column x 440");
            Check.Near(24f, SleepSummaryLayout.BodyLeft, 1e-4f, "body left 24");
            Check.True(SleepSummaryLayout.IsSalesBlockKind(SleepSummaryLayout.KindSale) && SleepSummaryLayout.IsSalesBlockKind(SleepSummaryLayout.KindSchemes), "sales block kinds");
            Check.False(SleepSummaryLayout.IsSalesBlockKind(SleepSummaryLayout.KindNet), "net is not in the sales block");

            // a normal day: single column, body == SleepSummaryFormat.Build[2..^1] (same order, same text)
            SleepSummary s = SampleSummary(3, "Ashford", 7);
            SleepLayout layout = SleepSummaryLayout.Build(s);
            NotNull(layout, "layout built");
            Check.False(layout.TwoColumns, "12-line day -> single column");
            Check.Equal("END OF DAY", layout.Kicker, "kicker");
            Check.Equal("Day 3 \u2014 Sleep Summary", layout.Title, "title");
            Check.Equal("Motel Room 14 \u00B7 Ashford \u00B7 07:00", layout.Room, "room line");
            Check.Equal("[Enter] Wake Up", layout.Hint, "hint");
            Check.Equal("Wake Up", layout.WakeLabel, "wake label");

            List<string> core = SleepSummaryFormat.Build(s);
            Check.Equal(core.Count - 3, layout.Left.Count, "body line count == Build minus title, room, hint (" + (core.Count - 3) + ")");
            Check.Equal(0, layout.Right.Count, "single column: right column empty");
            for (int i = 0; i < layout.Left.Count; i++)
            {
                Check.Equal(core[i + 2], layout.Left[i].Text, "body line " + i + " text == SleepSummaryFormat.Build line " + (i + 2));
                Check.Equal(0, layout.Left[i].Column, "left column index");
                Check.Equal(i, layout.Left[i].Row, "row index " + i);
            }
            Check.Equal("Bourbon \u00D712 \u2014 $180", layout.Left[0].Text, "sale line text");
            Check.Equal("sale:cream", layout.Left[0].Kind + ":" + layout.Left[0].Tint, "sale row cream");
            Check.Equal("salesTotal:cream", layout.Left[1].Kind + ":" + layout.Left[1].Tint, "sales total cream");
            Check.Equal("schemes:muted", layout.Left[2].Kind + ":" + layout.Left[2].Tint, "scheme breakdown muted");
            Check.Equal("income:cream", layout.Left[3].Kind + ":" + layout.Left[3].Tint, "income cream");
            Check.Equal("expenses:cream", layout.Left[4].Kind + ":" + layout.Left[4].Tint, "expenses cream");
            Check.Equal("laundered", layout.Left[5].Kind, "laundered present (laundered > 0)");
            Check.Equal("muted", layout.Left[5].Tint, "laundered muted");
            Check.Equal("net:amber", layout.Left[6].Kind + ":" + layout.Left[6].Tint, "positive net amber");
            Check.Equal("respect:cream", layout.Left[7].Kind + ":" + layout.Left[7].Tint, "respect cream");
            Check.Equal("heat:cream", layout.Left[8].Kind + ":" + layout.Left[8].Tint, "heat cream");
            Check.Equal("Tribute due Day 7 \u2014 $1,000 clean (3 days left)", layout.Left[9].Text, "tribute line text");
            Check.Equal("tribute:amber", layout.Left[9].Kind + ":" + layout.Left[9].Tint, "tribute due amber");
            Check.Equal("Autosaved (autosave)", layout.Left[10].Text, "autosave line text");
            Check.Equal("autosave:green", layout.Left[10].Kind + ":" + layout.Left[10].Tint, "autosaved green");
            Check.True(layout.Left[10].Mark, "autosaved line carries the green check mark");
            Check.False(layout.Left[0].Mark, "no check mark on ordinary lines");
            Check.Equal(11, layout.LineCount, "11 body lines shown");
            CheckLinesClamped(layout.Left, "single column");

            // net negative -> red; not autosaved (no error) -> "Not autosaved" muted; no check
            s.netChange = -40;
            s.autosaved = false;
            s.autosaveSlot = "";
            s.autosaveError = "";
            SleepLayout neg = SleepSummaryLayout.Build(s);
            SleepSummaryLine net = neg.Left[6];
            Check.Equal("net:red", net.Kind + ":" + net.Tint, "negative net red");
            Check.Equal(-40, s.netChange, "summary untouched by the layout");
            SleepSummaryLine auto = neg.Left[10];
            Check.Equal("Not autosaved", auto.Text, "not autosaved text");
            Check.Equal("autosave:muted", auto.Kind + ":" + auto.Tint, "not autosaved muted");
            Check.False(auto.Mark, "no check when not autosaved");

            // autosave failed (error set) -> failure copy in red
            s.autosaveError = "disk full";
            SleepLayout failed = SleepSummaryLayout.Build(s);
            Check.Equal("Autosave failed \u2014 save manually.", failed.Left[10].Text, "autosave failure copy");
            Check.Equal("autosave:red", failed.Left[10].Kind + ":" + failed.Left[10].Tint, "autosave failure red");
            Check.False(failed.Left[10].Mark, "no check on failure");

            // tribute variants: paid -> green; none -> muted
            s.tributePaidThisWeek = true;
            s.tributeDue = false;
            s.tributeLine = SleepSummaryFormat.TributeLine(false, true, 0, 1000, 0);
            SleepLayout paid = SleepSummaryLayout.Build(s);
            SleepSummaryLine paidLine = FindKind(paid.Left, SleepSummaryLayout.KindTribute);
            Check.Equal("Tribute paid this week", paidLine.Text, "tribute paid text");
            Check.Equal("tribute:green", paidLine.Kind + ":" + paidLine.Tint, "tribute paid green");
            s.tributePaidThisWeek = false;
            s.tributeLine = SleepSummaryFormat.TributeLine(false, false, 0, 1000, 0);
            SleepLayout none = SleepSummaryLayout.Build(s);
            Check.Equal("tribute:muted", FindKind(none.Left, SleepSummaryLayout.KindTribute).Kind + ":" + FindKind(none.Left, SleepSummaryLayout.KindTribute).Tint, "no tribute due muted");

            // no sales day -> "No sales today" (muted) and no "Sales total"/"Scheme breakdown"
            SleepSummary empty = new SleepSummary();
            empty.day = 1;
            empty.cityName = "Ashford";
            empty.hour = 7;
            empty.netChange = 0;
            empty.heatBefore = 20;
            empty.heatAfter = 20;
            empty.tributeDue = true;
            empty.tributeQuota = 1000;
            empty.tributeDueDay = 7;
            empty.tributeDaysLeft = 6;
            empty.tributeLine = SleepSummaryFormat.TributeLine(true, false, 7, 1000, 6);
            SleepLayout quiet = SleepSummaryLayout.Build(empty);
            Check.Equal("No sales today", quiet.Left[0].Text, "no sales day");
            Check.Equal("noSales:muted", quiet.Left[0].Kind + ":" + quiet.Left[0].Tint, "no sales muted");
            Check.Equal("Heat 20 \u2192 20 (no change overnight)", FindKind(quiet.Left, SleepSummaryLayout.KindHeat).Text, "heat no-change line");
            Check.Equal("Not autosaved", FindKind(quiet.Left, SleepSummaryLayout.KindAutosave).Text, "autosaved false without error -> Not autosaved");
            for (int i = 0; i < quiet.Left.Count; i++) Check.False(quiet.Left[i].Kind == SleepSummaryLayout.KindSalesTotal, "no sales total line without sales");
        }

        private static SleepSummaryLine FindKind(IList<SleepSummaryLine> lines, string kind)
        {
            for (int i = 0; i < lines.Count; i++) if (lines[i].Kind == kind) return lines[i];
            throw new Exception("no line of kind " + kind);
        }

        // ------------------------------------------------------------------ 2. two columns + overflow

        private static void SleepLayout_TwoColumns_Overflow_Autosave_TributeTints()
        {
            // 16 sale lines -> body = 16 sales + total + schemes + income + expenses + net + respect + heat + tribute + autosave = 25 -> two columns
            SleepSummary s = SampleSummary(3, "Ashford", 7);
            s.salesLines.Clear();
            s.laundered = 0;
            for (int i = 0; i < 16; i++) s.salesLines.Add(new SleepSaleLine { productId = "p" + i, productName = "Product " + i, units = 1, revenue = 100 + i });
            SleepLayout two = SleepSummaryLayout.Build(s);
            Check.True(two.TwoColumns, "25 body lines -> two columns");
            Check.True(two.Left.Count <= SleepSummaryLayout.MaxLinesPerColumn, "left column fits (" + two.Left.Count + ")");
            Check.True(two.Right.Count <= SleepSummaryLayout.MaxLinesPerColumn, "right column fits (" + two.Right.Count + ")");
            Check.Equal(25, two.LineCount, "all 25 lines shown");
            // left = sales block (16 sales + total + schemes = 18), right = the seven money/progress lines
            Check.Equal(18, two.Left.Count, "left column = sales block (18)");
            Check.Equal(7, two.Right.Count, "right column = income..autosave (7)");
            for (int i = 0; i < two.Left.Count; i++)
            {
                Check.True(SleepSummaryLayout.IsSalesBlockKind(two.Left[i].Kind), "left line " + i + " is a sales-block kind (" + two.Left[i].Kind + ")");
                Check.Equal(0, two.Left[i].Column, "left column index");
                Check.Equal(i, two.Left[i].Row, "left row " + i);
            }
            Check.Equal(SleepSummaryLayout.KindIncome, two.Right[0].Kind, "right column starts with Income");
            Check.Equal(SleepSummaryLayout.KindNet, two.Right[2].Kind, "right column [2] = net");
            Check.Equal(SleepSummaryLayout.KindTribute, two.Right[5].Kind, "right column [5] = tribute");
            Check.Equal(SleepSummaryLayout.KindAutosave, two.Right[6].Kind, "right column [6] = autosave");
            for (int i = 0; i < two.Right.Count; i++)
            {
                Check.Equal(1, two.Right[i].Column, "right column index");
                Check.Equal(i, two.Right[i].Row, "right row " + i);
                Check.False(SleepSummaryLayout.IsSalesBlockKind(two.Right[i].Kind), "right line " + i + " is not a sales-block kind");
            }
            CheckJobsClamped(two);

            // a column that would exceed 20 lines: 25 sales lines -> left = 19 lines + overflow marker
            SleepSummary big = SampleSummary(3, "Ashford", 7);
            big.salesLines.Clear();
            for (int i = 0; i < 25; i++) big.salesLines.Add(new SleepSaleLine { productId = "p" + i, productName = "Product " + i, units = 1, revenue = 100 + i });
            SleepLayout overflow = SleepSummaryLayout.Build(big);
            Check.True(overflow.TwoColumns, "many sales -> two columns");
            Check.Equal(SleepSummaryLayout.MaxLinesPerColumn, overflow.Left.Count, "left column capped at 20 (19 + overflow)");
            SleepSummaryLine last = overflow.Left[overflow.Left.Count - 1];
            Check.Equal(SleepSummaryLayout.KindOverflow, last.Kind, "last left line is the overflow marker");
            Check.Equal("muted", last.Tint, "overflow marker muted");
            Check.Equal("\u2026 +" + (27 - 19) + " more", last.Text, "overflow text counts the dropped lines (27 sales-block lines - 19 shown = 8)");
            for (int i = 0; i < overflow.Left.Count - 1; i++) Check.Equal(SleepSummaryLayout.KindSale, overflow.Left[i].Kind, "kept lines are sale rows");
            Check.True(overflow.Right.Count <= SleepSummaryLayout.MaxLinesPerColumn, "right column fits");
            Check.Equal(SleepSummaryLayout.KindIncome, overflow.Right[0].Kind, "right still starts with Income");

            // exactly 20 lines stay single column; 21 lines split
            SleepSummary edge = SampleSummary(3, "Ashford", 7);
            edge.salesLines.Clear();
            edge.laundered = 0;
            // body = sales + total + schemes + income + expenses + net + respect + heat + tribute + autosave = sales + 9
            for (int i = 0; i < 11; i++) edge.salesLines.Add(new SleepSaleLine { productId = "p" + i, productName = "P" + i, units = 1, revenue = 1 });
            SleepLayout at20 = SleepSummaryLayout.Build(edge);
            Check.Equal(20, at20.Left.Count + at20.Right.Count, "11 sales -> exactly 20 body lines");
            Check.False(at20.TwoColumns, "20 lines still single column");
            edge.salesLines.Add(new SleepSaleLine { productId = "p11", productName = "P11", units = 1, revenue = 1 });
            SleepLayout at21 = SleepSummaryLayout.Build(edge);
            Check.Equal(21, at21.Left.Count + at21.Right.Count, "12 sales -> 21 body lines");
            Check.True(at21.TwoColumns, "21 lines split into two columns");
            Check.Equal(14, at21.Left.Count, "left = 12 sales + total + schemes (14)");
            Check.Equal(7, at21.Right.Count, "right = 7 lines");
        }

        private static void CheckJobsClamped(SleepLayout layout)
        {
            CheckLinesClamped(layout.Left, "left column");
            CheckLinesClamped(layout.Right, "right column");
        }

        // ------------------------------------------------------------------ 3. real Core: sell -> Sleep -> autosave -> summary -> layout

        private static void SleepSummary_RealCore_Sell_Sleep_Autosave_Layout()
        {
            WorldCatalog catalog = NewCatalog();
            BalanceConfig cfg = NewConfig();
            InMemorySaveStore store = new InMemorySaveStore();
            SaveSystem saves = new SaveSystem(new ConstantStateSerializer(), store);
            GameManager gm = new GameManager(cfg, catalog, saves);
            gm.NewGame();
            Check.Equal(7L % 24L, gm.State.tickIndex % 24, "new game starts 07:00");
            Check.True(gm.Slots != null, "GameManager with a SaveSystem exposes Slots");

            // sell two bottles (the real ledger sale capture)
            SaleResult sale1;
            try { sale1 = gm.Sell(new MixedBatch("herb", null, 1.0f)); }
            catch (Exception ex) { throw new Exception("Sell(herb) threw: " + ex.Message); }
            Check.True(sale1.success, "fixture: Sell(herb) succeeds (" + sale1.error + ")");
            SaleResult sale2 = gm.Sell(new MixedBatch("herb", new[] { "chili" }, 1.0f));
            Check.True(sale2.success, "fixture: Sell(herb + chili) succeeds (" + sale2.error + ")");

            // preview before sleeping: not autosaved, same day
            SleepSummary preview = gm.PrepareSleepSummary();
            NotNull(preview, "PrepareSleepSummary returns a preview");
            Check.False(preview.autosaved, "preview is not autosaved");
            Check.Equal(1, preview.day, "preview covers day 1");
            SleepLayout previewLayout = SleepSummaryLayout.Build(preview);
            Check.Equal("Not autosaved", FindKind(previewLayout.Left, SleepSummaryLayout.KindAutosave).Text, "preview autosave line = Not autosaved");
            Check.Equal("Day 1 \u2014 Sleep Summary", previewLayout.Title, "preview title Day 1");
            Check.True(FindKind(previewLayout.Left, SleepSummaryLayout.KindSale).Text.IndexOf("\u00D7", StringComparison.Ordinal) > 0, "preview has the sale row (product ×N — $)");

            // Sleep(): advances to 07:00 next day, saves (legacy) + autosave slot, stores LastSleepSummary
            int ticks = gm.Sleep();
            Check.True(ticks > 0, "Sleep advanced ticks (" + ticks + ")");
            Check.Equal(7L, gm.State.tickIndex % 24, "woke at 07:00");
            Check.True(store.Written.Contains(SaveSystem.DefaultSlot), "legacy save written");
            Check.True(store.Written.Contains(SaveSlotManager.AutosaveSlot), "autosave slot written");
            SleepSummary s = gm.LastSleepSummary;
            NotNull(s, "Sleep() stored LastSleepSummary");
            Check.True(s.autosaved, "summary autosaved == true");
            Check.Equal("autosave", s.autosaveSlot, "autosaveSlot == autosave");
            Check.Equal("", s.autosaveError ?? "", "no autosave error");
            Check.Equal(1, s.day, "summary covers the day that ended (day 1)");
            Check.Equal(2, s.wakeDay, "wake day 2");
            Check.Equal(7, s.hour, "wake hour 7 (07:00)");
            Check.Equal("Day 2 \u00B7 07:00", s.autosaveAt, "autosaveAt Day 2 · 07:00");
            Check.Equal("Ashford", s.cityName, "city name from the catalog");
            Check.True(s.salesLines.Count >= 1, "leadger captured the sales (" + s.salesLines.Count + " lines)");
            Check.True(s.salesTotal > 0, "sales total > 0 (" + s.salesTotal + ")");

            List<string> lines = SleepSummaryFormat.Build(s);
            for (int i = 0; i < lines.Count; i++) Check.True(lines[i].Length <= SleepSummaryFormat.MaxLineLength, "Build line " + i + " <= 64: " + lines[i]);
            string body = SleepSummaryFormat.Body(s);
            Check.True(body.IndexOf("Day 1 \u2014 Sleep Summary", StringComparison.Ordinal) >= 0, "body has the title");
            Check.True(body.IndexOf("Motel Room 14 \u00B7 Ashford \u00B7 07:00", StringComparison.Ordinal) >= 0, "body has the room line");
            Check.True(body.IndexOf("Sales total:", StringComparison.Ordinal) >= 0, "body has the sales total");
            Check.True(body.IndexOf("Autosaved (autosave)", StringComparison.Ordinal) >= 0, "body has the autosave line");
            Check.True(body.IndexOf("[Enter] Wake Up", StringComparison.Ordinal) >= 0, "body has the hint");
            string tribute = FindLineByPrefix(lines, "Tribute ");
            Check.True(tribute.IndexOf("$", StringComparison.Ordinal) >= 0, "tribute line has a $ amount: " + tribute);
            Check.True(tribute.IndexOf("Day ", StringComparison.Ordinal) >= 0, "tribute line has the due day: " + tribute);
            Check.True(tribute.IndexOf("$1,000", StringComparison.Ordinal) >= 0, "tribute line shows the default $1,000 weekly bill: " + tribute);
            Check.True(tribute.IndexOf("5 days left", StringComparison.Ordinal) >= 0, "day 2 -> Day 7 due = 5 days left: " + tribute);

            SleepLayout layout = SleepSummaryLayout.Build(s);
            Check.Equal("Day 1 \u2014 Sleep Summary", layout.Title, "layout title");
            Check.Equal("Motel Room 14 \u00B7 Ashford \u00B7 07:00", layout.Room, "layout room");
            Check.Equal(lines.Count - 3, layout.Left.Count + layout.Right.Count, "layout body count == Build - 3");
            Check.Equal(lines[2], layout.Left[0].Text, "layout first body line == Build[2]");
            Check.Equal(lines[lines.Count - 2], LastBody(layout).Text, "layout last body line == Build[last-1] (autosave, before the hint)");
            SleepSummaryLine auto = FindKind(layout.Left, SleepSummaryLayout.KindAutosave);
            Check.Equal("Autosaved (autosave)", auto.Text, "real autosave line");
            Check.Equal("green", auto.Tint, "real autosave line green");
            Check.True(auto.Mark, "real autosave line carries the check mark");
            Check.Equal("amber", FindKind(layout.Left, SleepSummaryLayout.KindTribute).Tint, "tribute due amber");
            CheckJobsClamped(layout);
            Check.True(gm.LastSleepSummary == s, "LastSleepSummary stays until the next Sleep");

            // a second autosave failure path: store that refuses writes -> autosaved false + error
            InMemorySaveStore failing = new InMemorySaveStore();
            failing.ThrowOnWrite = true;
            SaveSystem badSaves = new SaveSystem(new ConstantStateSerializer(), failing);
            GameManager bad = new GameManager(NewConfig(), NewCatalog(), badSaves);
            bad.NewGame();
            bad.Sleep();
            SleepSummary badSummary = bad.LastSleepSummary;
            NotNull(badSummary, "failing autosave still stores a summary");
            Check.False(badSummary.autosaved, "autosaved false when the slot write fails");
            Check.True(!string.IsNullOrEmpty(badSummary.autosaveError), "autosave error recorded (" + badSummary.autosaveError + ")");
            SleepLayout badLayout = SleepSummaryLayout.Build(badSummary);
            SleepSummaryLine badAuto = FindKind(badLayout.Left, SleepSummaryLayout.KindAutosave);
            Check.Equal("Autosave failed \u2014 save manually.", badAuto.Text, "failure copy in the panel");
            Check.Equal("red", badAuto.Tint, "failure line red");
        }

        private static SleepSummaryLine LastBody(SleepLayout layout)
        {
            if (layout.Right.Count > 0) return layout.Right[layout.Right.Count - 1];
            return layout.Left[layout.Left.Count - 1];
        }

        private static string FindLineByPrefix(IList<string> lines, string prefix)
        {
            for (int i = 0; i < lines.Count; i++) if (lines[i].StartsWith(prefix, StringComparison.Ordinal)) return lines[i];
            throw new Exception("no line starting with '" + prefix + "'");
        }

        // ------------------------------------------------------------------ 4. bed hook (duck-typed reflection)

        private static void BedInteractable_Sleep_OpensSummaryStub_NullSafe()
        {
            SleepSummaryUI.ResetStub();
            GameManager gm = NewGame();
            SetInstance(gm);

            // no UI component in the scene -> the bed still sleeps (legacy behaviour), no exception
            BedInteractable bed = Attach<BedInteractable>("MotelBed");
            Check.False(bed.LastSummaryShown, "fresh bed: no summary shown");
            Check.True(bed.ShowSummary, "showSummary defaults to true");
            Check.Equal(BedInteractable.DefaultPrompt, bed.GetPromptText(), "default prompt unchanged");
            bed.Interact();
            Check.True(bed.LastTicksSlept > 0, "no UI: Sleep() still ran (ticks " + bed.LastTicksSlept + ")");
            Check.Equal("", bed.LastError, "no error");
            Check.False(bed.LastSummaryShown, "no UI: LastSummaryShown false");
            NotNull(gm.LastSleepSummary, "Sleep() stored the summary even without the panel");
            Check.Equal(0, SleepSummaryUI.ShowCalls, "no stub calls yet");

            // with the UI component in the scene -> Interact sleeps and opens the panel on the summary GameManager.Sleep() just stored
            SleepSummaryUI ui = Attach<SleepSummaryUI>("SleepSummaryUI");
            gm.NewGame();
            BedInteractable bed2 = Attach<BedInteractable>("MotelBed2");
            bed2.Interact();
            Check.True(bed2.LastTicksSlept > 0, "with UI: Sleep() ran");
            Check.True(bed2.LastSummaryShown, "with UI: summary shown");
            Check.Equal(1, SleepSummaryUI.ShowCalls, "stub ShowFor called once");
            Check.True(ReferenceEquals(SleepSummaryUI.LastSummary, gm.LastSleepSummary), "panel received the LastSleepSummary");
            Check.True(SleepSummaryUI.LastSummary.salesLines != null, "summary carries the sales list");

            // showSummary off -> sleeps silently
            gm.NewGame();
            SetField(bed2, "showSummary", false);
            bed2.Interact();
            Check.True(bed2.LastTicksSlept > 0, "showSummary off: Sleep() ran");
            Check.False(bed2.LastSummaryShown, "showSummary off: no panel");
            Check.Equal(1, SleepSummaryUI.ShowCalls, "showSummary off: stub not called again");

            // UI declines (ShowFor returns false) -> sleep result intact, LastSummaryShown false
            gm.NewGame();
            SetField(bed2, "showSummary", true);
            SleepSummaryUI.ReturnValue = false;
            bed2.Interact();
            Check.True(bed2.LastTicksSlept > 0, "ShowFor false: Sleep() ran");
            Check.False(bed2.LastSummaryShown, "ShowFor false: LastSummaryShown false");
            Check.Equal(1, SleepSummaryUI.ShowCalls, "ShowFor false: call counted as declined");
            SleepSummaryUI.ReturnValue = true;

            // direct static helper: null manager -> false; no throw
            Check.False(BedInteractable.TryShowSummary(null), "TryShowSummary(null) -> false");

            // no game -> "no active game", no summary
            SetInstance(null);
            BedInteractable bed3 = Attach<BedInteractable>("MotelBed3");
            bed3.Interact();
            Check.Equal("no active game", bed3.LastError, "no GameManager -> LastError");
            Check.False(bed3.LastSummaryShown, "no GameManager -> no summary");
            Check.Equal(0, bed3.LastTicksSlept, "no GameManager -> no sleep");

            SleepSummaryUI.ResetStub();
        }

        // ------------------------------------------------------------------ harness fakes

        private sealed class InMemorySaveStore : ISaveStore
        {
            public readonly Dictionary<string, string> Slots = new Dictionary<string, string>();
            public readonly List<string> Written = new List<string>();
            public bool ThrowOnWrite;
            public bool Exists(string slot) { return Slots.ContainsKey(slot); }
            public string Read(string slot) { return Slots[slot]; }
            public void Write(string slot, string content)
            {
                if (ThrowOnWrite) throw new System.IO.IOException("disk full");
                Slots[slot] = content;
                Written.Add(slot);
            }
            public void Delete(string slot) { Slots.Remove(slot); }
        }

        /// <summary>Trivial serializer: autosave only needs the SaveSystem.Save write path (no load in these tests).</summary>
        private sealed class ConstantStateSerializer : ISaveSerializer
        {
            public string Serialize(WorldState state) { return "{}"; }
            public WorldState Deserialize(string text) { return null; }
        }
    }
}

namespace Underlord.UI
{
    /// <summary>
    /// HARNESS STUB of the real SleepSummaryUI (Scripts/UI/SleepSummaryUI.cs is not compiled in
    /// HandsVerifier — UL.UI's panic-free panel lives in the temp UI harness + csc). Same full type
    /// name + the static bool ShowFor(GameManager) entry BedInteractable invokes through reflection.
    /// </summary>
    public class SleepSummaryUI : UnityEngine.MonoBehaviour
    {
        public static int ShowCalls;
        public static SleepSummary LastSummary;
        public static bool ReturnValue = true;

        public static void ResetStub()
        {
            ShowCalls = 0;
            LastSummary = null;
            ReturnValue = true;
        }

        /// <summary>Mirrors the real static: shows gm.LastSleepSummary (else the PrepareSleepSummary preview).</summary>
        public static bool ShowFor(GameManager gm)
        {
            if (!ReturnValue) return false;
            if (gm == null) return false;
            SleepSummary summary = gm.LastSleepSummary ?? gm.PrepareSleepSummary();
            if (summary == null) return false;
            ShowCalls++;
            LastSummary = summary;
            return true;
        }
    }
}
