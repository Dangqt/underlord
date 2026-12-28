using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Underlord.Core;

namespace Underlord.UI
{
    /// <summary>
    /// Snapshot the Tribute Prompt screen renders (pure view-model). Built from the real Core:
    /// TributeStatus (TributeRules.Status: phase "idle" | "due" | "stalled" | "over", quota,
    /// cleanCash, canAffordClean, dueTick, deadlineTick, ticksLeft, daysLeft, stalled, canStall,
    /// paidThisWeek, settledTick, runOver) + the BalanceConfig tunables (decision lead, stall
    /// grace / Respect / Heat penalties, strike Heat / aggression bump / strikes before loss) +
    /// the live Respect / home-city Heat / strike count used for the feedback lines.
    /// </summary>
    public sealed class TributePromptView
    {
        /// <summary>"idle" | "due" | "stalled" | "over" (TributeStatus.phase).</summary>
        public string Phase = "idle";
        public int Quota;
        public int CleanCash;
        public bool CanAffordClean;
        public long DueTick;
        public long DeadlineTick;
        public long TicksLeft;
        public int DaysLeft;
        public bool Stalled;
        public bool CanStall;
        public bool PaidThisWeek;
        public bool RunOver;
        public long SettledTick;
        public int HoursPerDay = 24;
        public int TicksPerHour = 1;
        public int DecisionLeadTicks = 24;
        public int StallGraceTicks = 24;
        public int StallRespectPenalty = 5;
        public int StallHeatPenalty = 10;
        public int StrikeHeat = 25;
        public int StrikeAggressionBump = 5;
        public int StrikesBeforeLoss = 2;
        /// <summary>Player Respect now (-1 = unknown).</summary>
        public int Respect = -1;
        /// <summary>Home-city Heat now (-1 = unknown).</summary>
        public int HomeHeat = -1;
        /// <summary>Strikes so far (-1 = unknown).</summary>
        public int Strikes = -1;

        /// <summary>Shortfall = quota - cleanCash (0 when affordable).</summary>
        public int Shortfall { get { return Quota > CleanCash ? Quota - CleanCash : 0; } }

        /// <summary>Grace window in in-game hours: StallGraceTicks / max(1, TicksPerHour).</summary>
        public int StallGraceHours { get { return StallGraceTicks > 0 ? StallGraceTicks / (TicksPerHour > 0 ? TicksPerHour : 1) : 0; } }
    }

    /// <summary>
    /// Phase 2 — pure, engine-free copy + view-model for the Weekly Tribute / Collection Prompt
    /// (Kessler's weekly clean bill; story-bible / plan sections 04-05; Wave G2 Core verbs).
    /// No UnityEngine types; Core numbers in, display strings out; every line is at most
    /// MaxLineLength (64) characters. Null-safe throughout.
    ///
    /// The quota comes from TributeStatus.quota (config-driven: baseTribute × (1 + tributeCityScaling ×
    /// ownedCities); $1,000 with no owned cities and the default config is only the example).
    ///
    /// Copy:
    ///   Kicker      "TRIBUTE"
    ///   Title       "Weekly tribute due" | "Stalled — grace period" | "Paid this week" (over, paid) |
    ///               "Tribute closed" (over, unpaid) | "Weekly tribute" (idle, unpaid) | "Paid this week" (idle, paid)
    ///   Quota       "$1,000 clean — you have $1,240" / "$1,000 clean — you have $310 (short $690)"
    ///   Deadline    "Due Day 7 · 22:00 · 1 day left" (or "due today" / "2 days left")
    ///               "Stalled — new deadline Day 8 · 22:00 · 48 h left"
    ///               "Next due Day 7 · 22:00" (idle) · "" (over)
    ///   Row 1 Pay   "Pay Clean — $1,000" (enabled) / "Pay Clean — need $690 more" (disabled)
    ///   Row 2 Stall "Stall — Respect −5 · Heat +10 · +24 h" (enabled) / "Stall — already used this week"
    ///               (stalled) / "Stall — unavailable" (window closed)
    ///   Row 3 Def.  "Default — strike, Heat +25, the bosses send a message" (or
    ///               "Default — strike 2 of 2 (run lost) · Heat +25" on the final strike)
    ///   Detail      per selected row: "Pay $1,000 clean now — settles this week." /
    ///               "Buys 24 h — Respect −5, home Heat +10." / "Strike +1, home Heat +25, rivals push harder."
    ///               (disabled notes: "Clean cash only — you are short $690.", "Already used this week.",
    ///               "Final strike — the run ends.")
    ///   Confirm     "Default tribute? Press Enter again — this costs a strike." (Default armed)
    ///   Hint        "[W/S] choose · [Enter] confirm · [Esc] remind me later"
    ///   Feedback    "Paid $1,000 clean — the bosses are pleased." ·
    ///               "Stalled — Respect 14 → 9, Heat 31 → 41." · "Defaulted — strike 1 of 2." ·
    ///               "Defaulted — strike 2 of 2. The run is over." · Core refusal text verbatim
    /// </summary>
    public static class TributePromptFormat
    {
        public const int MaxLineLength = 64;

        public const string KickerText = "TRIBUTE";
        public const string TitleDue = "Weekly tribute due";
        public const string TitleStalled = "Stalled \u2014 grace period";
        public const string TitlePaid = "Paid this week";
        public const string TitleClosed = "Tribute closed";
        public const string TitleIdle = "Weekly tribute";
        public const string HintText = "[W/S] choose \u00B7 [Enter] confirm \u00B7 [Esc] remind me later";
        public const string DefaultConfirm = "Default tribute? Press Enter again \u2014 this costs a strike.";
        public const string LaterLabel = "Remind me later";
        public const string RunOverLine = "The run is over.";
        public const string NoGameFeedback = "No active game.";

        public const int RowPay = 0;
        public const int RowStall = 1;
        public const int RowDefault = 2;
        public const int RowCount = 3;

        /// <summary>When ticksLeft &lt;= this, a snoozed prompt re-opens even inside the same in-game hour.</summary>
        public const int SnoozeDeadlineTicks = 6;

        public const string Dot = " \u00B7 ";
        public const string Dash = " \u2014 ";
        public const string Arrow = " \u2192 ";
        public const string Minus = "\u2212";
        private const string Ellipsis = "\u2026";

        // ------------------------------------------------------------------ snapshot builders

        /// <summary>Snapshot from the current game: TributeStatus + BalanceConfig tunables + Respect / home Heat / strikes. Null game -> a default view (idle).</summary>
        public static TributePromptView FromGame(GameManager gm)
        {
            if (gm == null || gm.State == null || gm.State.player == null) return new TributePromptView();
            return From(gm.TributeStatus, gm.Config, gm.State);
        }

        /// <summary>Snapshot from a TributeStatus + config + state (any may be null: config -> default tunables, state -> Respect/Heat/strikes stay -1).</summary>
        public static TributePromptView From(TributeStatus status, BalanceConfig cfg, WorldState state)
        {
            TributePromptView v = new TributePromptView();
            if (cfg != null)
            {
                v.HoursPerDay = cfg.hoursPerDay > 0 ? cfg.hoursPerDay : 24;
                v.TicksPerHour = cfg.ticksPerHour > 0 ? cfg.ticksPerHour : 1;
                v.DecisionLeadTicks = Math.Max(0, cfg.tributeDecisionLeadTicks);
                v.StallGraceTicks = Math.Max(0, cfg.tributeStallGraceTicks);
                v.StallRespectPenalty = Math.Max(0, cfg.tributeStallRespectPenalty);
                v.StallHeatPenalty = Math.Max(0, cfg.tributeStallHeatPenalty);
                v.StrikeHeat = Math.Max(0, cfg.strikeHeat);
                v.StrikeAggressionBump = Math.Max(0, cfg.strikeAggressionBump);
                v.StrikesBeforeLoss = cfg.strikesBeforeLoss;
            }
            if (state != null && state.player != null)
            {
                PlayerProgress p = state.player;
                v.Respect = p.respect;
                v.Strikes = p.strikes;
                CityState home = state.FindCity(p.homeCityId);
                if (home == null && state.cities != null && state.cities.Count > 0) home = state.cities[0];
                if (home != null) v.HomeHeat = home.heat;
            }
            if (status == null) return v;
            v.Phase = string.IsNullOrEmpty(status.phase) ? "idle" : status.phase;
            v.Quota = status.quota;
            v.CleanCash = status.cleanCash;
            v.CanAffordClean = status.canAffordClean;
            v.DueTick = status.dueTick;
            v.DeadlineTick = status.deadlineTick > 0 ? status.deadlineTick : status.dueTick;
            v.TicksLeft = status.ticksLeft;
            v.DaysLeft = status.daysLeft;
            v.Stalled = status.stalled;
            v.CanStall = status.canStall;
            v.PaidThisWeek = status.paidThisWeek;
            v.RunOver = status.runOver;
            v.SettledTick = status.settledTick;
            return v;
        }

        // ------------------------------------------------------------------ primitives

        public static string Clamp(string line)
        {
            if (line == null) return "";
            if (line.Length <= MaxLineLength) return line;
            return line.Substring(0, MaxLineLength - 1).TrimEnd() + Ellipsis;
        }

        /// <summary>Whole dollars with thousands separators and a $: "$1,240" (magnitude).</summary>
        public static string Money(int value)
        {
            long v = value;
            long abs = v < 0 ? -v : v;
            return "$" + abs.ToString("N0", CultureInfo.InvariantCulture);
        }

        public static string Number(int value)
        {
            long v = value;
            long abs = v < 0 ? -v : v;
            return abs.ToString("N0", CultureInfo.InvariantCulture);
        }

        /// <summary>24-hour clock from an hour-of-day: 22 -> "22:00" (clamped).</summary>
        public static string HourText(int hour)
        {
            int h = hour < 0 ? 0 : (hour > 23 ? 23 : hour);
            return h.ToString("00", CultureInfo.InvariantCulture) + ":00";
        }

        /// <summary>GameClock.DayOf for a tick with the view's clock (hoursPerDay × ticksPerHour ticks per day; tick 0 = Day 1 00:00).</summary>
        public static int DayOfTick(long tick, TributePromptView view)
        {
            if (tick < 0) tick = 0;
            long ticksPerDay = (long)(view != null && view.HoursPerDay > 0 ? view.HoursPerDay : 24) * (long)(view != null && view.TicksPerHour > 0 ? view.TicksPerHour : 1);
            return (int)(tick / ticksPerDay) + 1;
        }

        /// <summary>GameClock.HourOf for a tick with the view's clock.</summary>
        public static int HourOfTick(long tick, TributePromptView view)
        {
            if (tick < 0) tick = 0;
            int hpd = view != null && view.HoursPerDay > 0 ? view.HoursPerDay : 24;
            int tph = view != null && view.TicksPerHour > 0 ? view.TicksPerHour : 1;
            return (int)((tick / tph) % hpd);
        }

        /// <summary>"Day 7 · 22:00" for a tick.</summary>
        public static string TickLabel(long tick, TributePromptView view)
        {
            return "Day " + DayOfTick(tick, view).ToString(CultureInfo.InvariantCulture) + Dot + HourText(HourOfTick(tick, view));
        }

        /// <summary>Short time-left phrase: daysLeft &lt;= 0 -> "due today", 1 -> "1 day left", else "N days left".</summary>
        public static string TimeLeftText(int daysLeft)
        {
            if (daysLeft <= 0) return "due today";
            if (daysLeft == 1) return "1 day left";
            return daysLeft.ToString(CultureInfo.InvariantCulture) + " days left";
        }

        // ------------------------------------------------------------------ header lines

        public static string Kicker(TributePromptView view)
        {
            return KickerText;
        }

        public static string Title(TributePromptView view)
        {
            if (view == null) return "";
            switch (view.Phase)
            {
                case "due": return TitleDue;
                case "stalled": return TitleStalled;
                case "over": return view.PaidThisWeek ? TitlePaid : TitleClosed;
                default: return view.PaidThisWeek ? TitlePaid : TitleIdle;
            }
        }

        /// <summary>"$1,000 clean — you have $1,240" or "$1,000 clean — you have $310 (short $690)".</summary>
        public static string QuotaLine(TributePromptView view)
        {
            if (view == null) return "";
            string s = Money(view.Quota) + " clean" + Dash + "you have " + Money(view.CleanCash);
            int shortfall = view.Shortfall;
            if (shortfall > 0) s += " (short " + Money(shortfall) + ")";
            return Clamp(s);
        }

        /// <summary>
        /// due: "Due Day 7 · 22:00 · 1 day left" (or "due today" / "N days left");
        /// stalled: "Stalled — new deadline Day 8 · 22:00 · 48 h left";
        /// idle: "Next due Day 7 · 22:00"; over: "".
        /// </summary>
        public static string DeadlineLine(TributePromptView view)
        {
            if (view == null) return "";
            if (view.Phase == "over") return "";
            if (view.Phase == "stalled")
            {
                int hours = view.TicksLeft > 0 ? (int)(view.TicksLeft / (view.TicksPerHour > 0 ? view.TicksPerHour : 1)) : 0;
                if (hours < 0) hours = 0;
                return Clamp("Stalled" + Dash + "new deadline " + TickLabel(view.DeadlineTick, view) + Dot + hours.ToString(CultureInfo.InvariantCulture) + " h left");
            }
            if (view.Phase == "due")
            {
                return Clamp("Due " + TickLabel(view.DeadlineTick > 0 ? view.DeadlineTick : view.DueTick, view) + Dot + TimeLeftText(view.DaysLeft));
            }
            if (view.DueTick > 0) return Clamp("Next due " + TickLabel(view.DueTick, view));
            return "";
        }

        // ------------------------------------------------------------------ the three rows

        /// <summary>True while the bill is open for a decision (phase due or stalled).</summary>
        public static bool IsOpenPhase(TributePromptView view)
        {
            return view != null && (view.Phase == "due" || view.Phase == "stalled");
        }

        /// <summary>Row enabled? Pay needs canAffordClean; Stall needs canStall; Default is always available while the bill is open.</summary>
        public static bool RowEnabled(TributePromptView view, int row)
        {
            if (!IsOpenPhase(view)) return false;
            if (row == RowPay) return view.CanAffordClean;
            if (row == RowStall) return view.CanStall;
            if (row == RowDefault) return true;
            return false;
        }

        /// <summary>First enabled row (Pay when affordable, else Default); -1 when the bill is not open.</summary>
        public static int FirstEnabledRow(TributePromptView view)
        {
            if (RowEnabled(view, RowPay)) return RowPay;
            if (RowEnabled(view, RowStall)) return RowStall;
            if (RowEnabled(view, RowDefault)) return RowDefault;
            return -1;
        }

        /// <summary>Next enabled row from <paramref name="from"/> in direction <paramref name="delta"/> (+1/-1), wrapping; -1 when none.</summary>
        public static int NextEnabledRow(TributePromptView view, int from, int delta)
        {
            if (view == null || delta == 0) return RowEnabled(view, from) ? from : FirstEnabledRow(view);
            int step = delta > 0 ? 1 : -1;
            int cur = from;
            for (int i = 0; i < RowCount; i++)
            {
                cur = ((cur + step) % RowCount + RowCount) % RowCount;
                if (RowEnabled(view, cur)) return cur;
            }
            return FirstEnabledRow(view);
        }

        /// <summary>The row label: "Pay Clean — $1,000" / "Pay Clean — need $690 more"; "Stall — Respect −5 · Heat +10 · +24 h" / "Stall — already used this week" / "Stall — unavailable"; "Default — strike, Heat +25, the bosses send a message" / "Default — strike 2 of 2 (run lost) · Heat +25".</summary>
        public static string RowLabel(TributePromptView view, int row)
        {
            if (view == null) return "";
            if (row == RowPay)
            {
                if (RowEnabled(view, row)) return Clamp("Pay Clean" + Dash + Money(view.Quota));
                if (view.Shortfall > 0) return Clamp("Pay Clean" + Dash + "need " + Money(view.Shortfall) + " more");
                return "Pay Clean" + Dash + "unavailable";
            }
            if (row == RowStall)
            {
                if (RowEnabled(view, row))
                {
                    return Clamp("Stall" + Dash + "Respect " + Minus + view.StallRespectPenalty.ToString(CultureInfo.InvariantCulture)
                        + Dot + "Heat +" + view.StallHeatPenalty.ToString(CultureInfo.InvariantCulture)
                        + Dot + "+" + view.StallGraceHours.ToString(CultureInfo.InvariantCulture) + " h");
                }
                if (view.Stalled) return "Stall" + Dash + "already used this week";
                return "Stall" + Dash + "unavailable";
            }
            if (row == RowDefault)
            {
                int strikes = view.Strikes >= 0 ? view.Strikes : 0;
                int beforeLoss = view.StrikesBeforeLoss;
                if (beforeLoss > 0 && strikes + 1 >= beforeLoss)
                {
                    return Clamp("Default" + Dash + "strike " + (strikes + 1).ToString(CultureInfo.InvariantCulture) + " of "
                        + beforeLoss.ToString(CultureInfo.InvariantCulture) + " (run lost)" + Dot + "Heat +" + view.StrikeHeat.ToString(CultureInfo.InvariantCulture));
                }
                return Clamp("Default" + Dash + "strike, Heat +" + view.StrikeHeat.ToString(CultureInfo.InvariantCulture) + ", the bosses send a message");
            }
            return "";
        }

        /// <summary>What the selected row does (or why it is disabled): pay amount; stall penalties + grace; default strike / heat / rival push.</summary>
        public static string DetailLine(TributePromptView view, int row)
        {
            if (view == null) return "";
            if (row == RowPay)
            {
                if (RowEnabled(view, row)) return Clamp("Pay " + Money(view.Quota) + " clean now" + Dash + "settles this week.");
                if (view.Shortfall > 0) return Clamp("Clean cash only" + Dash + "you are short " + Money(view.Shortfall) + ".");
                return "Not available right now.";
            }
            if (row == RowStall)
            {
                if (RowEnabled(view, row))
                {
                    return Clamp("Buys " + view.StallGraceHours.ToString(CultureInfo.InvariantCulture) + " h" + Dash + "Respect " + Minus
                        + view.StallRespectPenalty.ToString(CultureInfo.InvariantCulture) + ", home Heat +" + view.StallHeatPenalty.ToString(CultureInfo.InvariantCulture) + ".");
                }
                if (view.Stalled) return "Already used this week.";
                return "Not available right now.";
            }
            if (row == RowDefault)
            {
                int strikes = view.Strikes >= 0 ? view.Strikes : 0;
                int beforeLoss = view.StrikesBeforeLoss;
                if (beforeLoss > 0 && strikes + 1 >= beforeLoss) return "Final strike" + Dash + "the run ends.";
                return Clamp("Strike +1, home Heat +" + view.StrikeHeat.ToString(CultureInfo.InvariantCulture) + ", rivals push harder.");
            }
            return "";
        }

        public static string ConfirmLine(bool defaultArmed)
        {
            return defaultArmed ? DefaultConfirm : "";
        }

        public static string Hint(TributePromptView view)
        {
            return HintText;
        }

        // ------------------------------------------------------------------ feedback

        public static string PaidFeedback(int quota)
        {
            return Clamp("Paid " + Money(quota) + " clean" + Dash + "the bosses are pleased.");
        }

        public static string StallFeedback(int respectBefore, int respectAfter, int heatBefore, int heatAfter)
        {
            return Clamp("Stalled" + Dash + "Respect " + respectBefore.ToString(CultureInfo.InvariantCulture) + Arrow + respectAfter.ToString(CultureInfo.InvariantCulture)
                + ", Heat " + heatBefore.ToString(CultureInfo.InvariantCulture) + Arrow + heatAfter.ToString(CultureInfo.InvariantCulture) + ".");
        }

        /// <summary>"Defaulted — strike 1 of 2." (plus " The run is over." on the strike that ends the run).</summary>
        public static string DefaultFeedback(int strikes, int strikesBeforeLoss)
        {
            string s = "Defaulted" + Dash + "strike " + strikes.ToString(CultureInfo.InvariantCulture) + " of " + strikesBeforeLoss.ToString(CultureInfo.InvariantCulture) + ".";
            if (strikesBeforeLoss > 0 && strikes >= strikesBeforeLoss) s += " " + RunOverLine;
            return Clamp(s);
        }

        /// <summary>The Core refusal text verbatim (clamped); empty -> "Refused.".</summary>
        public static string ErrorFeedback(string coreError)
        {
            string e = coreError != null ? coreError.Trim() : "";
            if (e.Length == 0) return "Refused.";
            return Clamp(e);
        }

        // ------------------------------------------------------------------ whole screen body

        /// <summary>
        /// Every text of the prompt in display order, each clamped to 64 characters: title, quota
        /// line, deadline line (when non-empty), the three row labels, the detail line for
        /// <paramref name="selectedRow"/>, the Default confirm line (only when <paramref name="defaultArmed"/>
        /// and the Default row is selected) and the hint. Null view -> empty list.
        /// </summary>
        public static List<string> Build(TributePromptView view, int selectedRow = 0, bool defaultArmed = false)
        {
            List<string> lines = new List<string>();
            if (view == null) return lines;
            lines.Add(Clamp(Title(view)));
            lines.Add(Clamp(QuotaLine(view)));
            string deadline = DeadlineLine(view);
            if (deadline.Length > 0) lines.Add(Clamp(deadline));
            for (int row = 0; row < RowCount; row++) lines.Add(Clamp(RowLabel(view, row)));
            int sel = selectedRow < 0 ? 0 : (selectedRow >= RowCount ? RowCount - 1 : selectedRow);
            lines.Add(Clamp(DetailLine(view, sel)));
            if (defaultArmed && sel == RowDefault) lines.Add(Clamp(DefaultConfirm));
            lines.Add(Clamp(HintText));
            return lines;
        }
    }
}
