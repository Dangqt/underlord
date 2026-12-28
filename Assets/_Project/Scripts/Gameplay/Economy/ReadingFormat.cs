using System;
using System.Collections.Generic;
using Underlord.Core;

namespace Underlord.UI
{
    /// <summary>One fate row of The Reading: one of the four endings plus its ruthless-lock state.</summary>
    public struct ReadingFateRow
    {
        /// <summary>Core ending id (Endings.All): ending_untouchable / ending_kingpin / ending_fall / ending_ghost.</summary>
        public string id;
        /// <summary>Short ending name ("Iron Don" / "Legitimate Tycoon" / "King of Ashes" / "The Ghost").</summary>
        public string name;
        /// <summary>One-line tagline of the fate ("one hand on every string", ...).</summary>
        public string tagline;
        /// <summary>True when a forced head locks this fate (ruthless reading locks Iron Don and Legitimate Tycoon).</summary>
        public bool locked;
        /// <summary>"Locked — the O'Kane head holds out." when locked, "" otherwise.</summary>
        public string lockLine;
    }

    /// <summary>
    /// Phase 3 UI (T-52) — engine-free copy + row rules for The Reading (final council decision
    /// UI: the 8 Charter strips, the 3 house heads, the 4 fates). Pure BCL (no UnityEngine; reads
    /// the Core ReturnTrackView / ReturnTrackHead / ReturnTrackStrip snapshot types), namespace
    /// Underlord.UI, assembly UL.Gameplay (EditMode-testable + compiled by Tools/WarRoomVerifier).
    ///
    /// Fates (order = Endings.All; real Core ids, short names from SyndicateFormat.EndingShortTitle):
    ///   0 ending_untouchable  Iron Don          — one hand on every string
    ///   1 ending_kingpin      Legitimate Tycoon — the corridor goes clean
    ///   2 ending_fall         King of Ashes     — burn what you can't hold
    ///   3 ending_ghost        The Ghost         — vanish with the chair
    /// Ruthless lock (ReturnTrackRules.IsEndingLockedByReading): ANY forced head locks
    /// Iron Don and Legitimate Tycoon; King of Ashes and The Ghost stay open. The locked rows carry
    /// "Locked — the <House>[, <House> and <House>] head(s) hold out." (the same house names Core's
    /// TryChooseEnding refusal names). Locked fates are skipped by selection.
    ///
    /// Strips: "I · Ashford — the first still" (roman numeral from ReturnTrackStrip.order 1..8,
    /// city + clause; not-owned strips read "… — not laid yet").
    /// Seats: "Siobhan O'Kane — the Mother of the Corridor" (head.label) + state text:
    ///   witnessed / standing  → "Seated ✓"          (stands for the reading by right)
    ///   forced / leverage     → "Forced — leverage"  (forced past with a leverage token)
    ///   hostile               → "Hostile — holds out" (her city is held, witness condition unmet)
    ///   seated                → "Standing"           (not seated yet: still standing)
    /// Progress: "Strips 8 / 8 · Seats 3 / 3".
    /// Two-step confirm: idle "[Enter] Hold the Reading"; armed "This ends the run. Press Enter again."
    /// Hint: "[W/S] fate · [Enter] hold the Reading · [Esc] back".
    /// Every row / detail / feedback line is clipped to MaxLineLength (64) with "…".
    /// Null-safe throughout (null view / head / strip / error).
    /// </summary>
    public static class ReadingFormat
    {
        public const string Title = "THE READING";
        public const string Kicker = "THE CORRIDOR DECIDES";
        public const string Hint = "[W/S] fate · [Enter] hold the Reading · [Esc] back";
        public const string HoldButtonLabel = "Hold the Reading";
        public const string HoldPrompt = "[Enter] Hold the Reading";
        public const string ArmLine = "This ends the run. Press Enter again.";
        public const string StripsHeader = "THE CHARTER · EIGHT STRIPS";
        public const string SeatsHeader = "THE THREE SEATS";
        public const string FatesHeader = "THE CORRIDOR'S FATE";
        public const string EmptyLine = "The board is empty.";
        public const string NotReadyLine = "The Reading is not ready yet.";
        public const string DefaultRefusalLine = "The Reading refused.";
        public const string LockedPrefix = "Locked — ";
        public const string Separator = " — ";
        public const string Dot = " · ";
        public const string Dash = "—";

        public const int FateCount = 4;
        public const int StripCount = 8;
        public const int SeatCount = 3;
        public const int MaxLineLength = 64;

        public const string SeatStateWitnessed = "Seated ✓";
        public const string SeatStateForced = "Forced — leverage";
        public const string SeatStateHostile = "Hostile — holds out";
        public const string SeatStateStanding = "Standing";

        private static readonly string[] FateTaglines =
        {
            "one hand on every string",
            "the corridor goes clean",
            "burn what you can't hold",
            "vanish with the chair"
        };

        private static readonly string[] FateDetails =
        {
            "Every city, every seat, every string answers to you.",
            "The money comes clean and the name goes on the letterhead.",
            "If you can't keep it, nobody else gets to.",
            "The chair stays warm. You're already three states away."
        };

        private static readonly string[] RomanNumerals = { "I", "II", "III", "IV", "V", "VI", "VII", "VIII" };

        // ------------------------------------------------------------------ fates

        /// <summary>Ending id of fate `index` (0..3 = Endings.All order); "" out of range.</summary>
        public static string FateId(int index)
        {
            if (index < 0 || index >= Endings.All.Length) return "";
            return Endings.All[index];
        }

        /// <summary>Short name of fate `index` ("Iron Don" / "Legitimate Tycoon" / "King of Ashes" / "The Ghost"); "" out of range.</summary>
        public static string FateName(int index)
        {
            return SyndicateFormat.EndingShortTitle(FateId(index));
        }

        /// <summary>Tagline of fate `index` ("one hand on every string", ...); "" out of range.</summary>
        public static string FateTagline(int index)
        {
            if (index < 0 || index >= FateTaglines.Length) return "";
            return FateTaglines[index];
        }

        /// <summary>Detail line of an unlocked fate `index`; "" out of range.</summary>
        public static string FateDetailText(int index)
        {
            if (index < 0 || index >= FateDetails.Length) return "";
            return FateDetails[index];
        }

        /// <summary>True when `endingId` is one of the four Reading fates.</summary>
        public static bool IsFateId(string endingId)
        {
            return !string.IsNullOrEmpty(endingId) && Array.IndexOf(Endings.All, endingId) >= 0;
        }

        /// <summary>Reading lock rule (mirrors ReturnTrackRules.IsEndingLockedByReading): any forced head (ruthless) locks Iron Don + Legitimate Tycoon.</summary>
        public static bool IsFateLocked(bool ruthless, int index)
        {
            if (!ruthless) return false;
            string id = FateId(index);
            return id == Endings.Untouchable || id == Endings.Kingpin;
        }

        /// <summary>
        /// "Locked — the O'Kane head holds out." / "Locked — the O'Kane and Beaumont heads hold out." /
        /// "Locked — the O'Kane, Beaumont and Halloran heads hold out." from the forced heads of
        /// the view (in head order); "" when no head was forced.
        /// </summary>
        public static string LockLine(ReturnTrackView view)
        {
            if (view == null || view.heads == null) return "";
            string a = "", b = "", c = "";
            int count = 0;
            for (int i = 0; i < view.heads.Count; i++)
            {
                ReturnTrackHead head = view.heads[i];
                if (head == null) continue;
                bool forced = head.forced || head.state == ReturnHeadStates.Leverage;
                if (!forced) continue;
                string house = ReturnTrackRules.HouseLabel(head.houseId);
                if (house.Length == 0) continue;
                if (count == 0) a = house;
                else if (count == 1) b = house;
                else if (count == 2) c = house;
                count++;
            }
            if (count == 0) return "";
            string line;
            if (count == 1) line = LockedPrefix + "the " + a + " head holds out.";
            else if (count == 2) line = LockedPrefix + "the " + a + " and " + b + " heads hold out.";
            else line = LockedPrefix + "the " + a + ", " + b + " and " + c + " heads hold out.";
            return Clip(line, MaxLineLength);
        }

        /// <summary>Builds the four fate rows from a ReturnTrack view (null view → four unlocked fates).</summary>
        public static ReadingFateRow[] Fates(ReturnTrackView view)
        {
            bool ruthless = view != null && view.ruthless;
            string lockLine = ruthless ? LockLine(view) : "";
            ReadingFateRow[] rows = new ReadingFateRow[FateCount];
            for (int i = 0; i < FateCount; i++)
            {
                ReadingFateRow row = new ReadingFateRow();
                row.id = FateId(i);
                row.name = FateName(i);
                row.tagline = FateTagline(i);
                row.locked = IsFateLocked(ruthless, i);
                row.lockLine = row.locked ? lockLine : "";
                rows[i] = row;
            }
            return rows;
        }

        /// <summary>"&gt; Iron Don — one hand on every string" (selected), "Iron Don — one hand on every string", or "Iron Don — Locked — the O'Kane head holds out." when locked.</summary>
        public static string FateRow(ReadingFateRow fate, bool selected)
        {
            string name = Clean(fate.name);
            if (name.Length == 0) return "";
            if (fate.locked)
            {
                string lockLine = Clean(fate.lockLine);
                if (lockLine.Length > 0) return Clip(name + Separator + lockLine, MaxLineLength);
                return Clip(name + Separator + LockedPrefix.Trim(), MaxLineLength);
            }
            string line = (selected ? "> " : "") + name + Separator + Clean(fate.tagline);
            return Clip(line, MaxLineLength);
        }

        /// <summary>Detail line for the selected fate: the lock line when locked, else the fate detail text.</summary>
        public static string FateDetail(ReadingFateRow fate)
        {
            if (fate.locked)
            {
                string lockLine = Clean(fate.lockLine);
                return lockLine.Length > 0 ? lockLine : LockedPrefix.Trim();
            }
            for (int i = 0; i < FateCount; i++)
                if (FateId(i) == fate.id) return FateDetailText(i);
            return Clean(fate.tagline);
        }

        // ------------------------------------------------------------------ selection (skips locked)

        /// <summary>First unlocked fate index (0..3), or -1 when every fate is locked / null.</summary>
        public static int FirstSelectable(IList<ReadingFateRow> fates)
        {
            if (fates == null) return -1;
            for (int i = 0; i < fates.Count; i++)
                if (!fates[i].locked) return i;
            return -1;
        }

        /// <summary>
        /// Moves the selection by `delta` steps through unlocked fates only, wrapping around the
        /// four rows. Stays on `current` when nothing else is selectable.
        /// </summary>
        public static int NextSelectable(IList<ReadingFateRow> fates, int current, int delta)
        {
            if (fates == null || fates.Count == 0) return -1;
            int count = fates.Count;
            int index = current < 0 || current >= count ? FirstSelectable(fates) : current;
            if (index < 0) return -1;
            if (delta == 0) return index;
            int step = delta > 0 ? 1 : -1;
            int steps = delta > 0 ? delta : -delta;
            int guard = count * (steps + 1) + count;
            int remaining = steps;
            while (remaining > 0 && guard-- > 0)
            {
                index = ((index + step) % count + count) % count;
                if (!fates[index].locked) remaining--;
            }
            return index;
        }

        // ------------------------------------------------------------------ strips + seats

        /// <summary>Roman numeral for a strip order 1..8 ("I".."VIII"); "" out of range.</summary>
        public static string StripRoman(int order)
        {
            if (order < 1 || order > RomanNumerals.Length) return "";
            return RomanNumerals[order - 1];
        }

        /// <summary>"I · Ashford — the first still" (not owned: "I · Ashford — not laid yet"); "" for null.</summary>
        public static string StripRow(ReturnTrackStrip strip)
        {
            if (strip == null) return "";
            string roman = StripRoman(strip.order);
            if (roman.Length == 0) roman = Dash;
            string city = ValueOr(strip.cityName, Dash);
            if (!strip.owned) return Clip(roman + Dot + city + Separator + "not laid yet", MaxLineLength);
            string clause = ValueOr(strip.clause, Dash);
            return Clip(roman + Dot + city + Separator + clause, MaxLineLength);
        }

        /// <summary>Seat label: head.label ("Siobhan O'Kane — the Mother of the Corridor"), else name — title; "" for null.</summary>
        public static string SeatRow(ReturnTrackHead head)
        {
            if (head == null) return "";
            string label = Clean(head.label);
            if (label.Length > 0) return Clip(label, MaxLineLength);
            string name = Clean(head.name);
            if (name.Length == 0) return "";
            string title = Clean(head.title);
            return Clip(title.Length > 0 ? name + Separator + title : name, MaxLineLength);
        }

        /// <summary>
        /// Seat state text for a head state id: witnessed/standing → "Seated ✓"; forced/leverage →
        /// "Forced — leverage"; hostile → "Hostile — holds out"; seated → "Standing"; anything
        /// else → "Standing".
        /// </summary>
        public static string SeatStateText(string stateId, bool witnessed, bool forced)
        {
            if (forced || stateId == ReturnHeadStates.Leverage) return SeatStateForced;
            if (witnessed || stateId == ReturnHeadStates.Standing) return SeatStateWitnessed;
            if (stateId == ReturnHeadStates.Hostile) return SeatStateHostile;
            return SeatStateStanding;
        }

        /// <summary>Seat state text for a head row (SeatStateText with the head's state/witnessed/forced flags).</summary>
        public static string SeatStateText(ReturnTrackHead head)
        {
            if (head == null) return "";
            return SeatStateText(head.state, head.witnessed, head.forced);
        }

        // ------------------------------------------------------------------ header / progress / feedback

        /// <summary>"Strips 8 / 8 · Seats 3 / 3" (heads standing + forced); null view → "Strips 0 / 8 · Seats 0 / 3".</summary>
        public static string ProgressLine(ReturnTrackView view)
        {
            int owned = view != null ? view.fragmentsOwned : 0;
            int stripsTotal = view != null && view.fragmentsTotal > 0 ? view.fragmentsTotal : StripCount;
            int seated = view != null ? view.headsStanding + view.headsForced : 0;
            int headsTotal = view != null && view.headsTotal > 0 ? view.headsTotal : SeatCount;
            return "Strips " + owned + " / " + stripsTotal + Dot + "Seats " + seated + " / " + headsTotal;
        }

        /// <summary>Prompt line for the Hold pill: armed → "This ends the run. Press Enter again."; else "[Enter] Hold the Reading".</summary>
        public static string ConfirmLine(bool armed)
        {
            return armed ? ArmLine : HoldPrompt;
        }

        /// <summary>Red refusal line: the Core TryChooseEnding error verbatim (trimmed, clipped 64); empty → "The Reading refused.".</summary>
        public static string RefusalLine(string coreError)
        {
            string error = Clean(coreError);
            if (error.Length == 0) return DefaultRefusalLine;
            return Clip(error, MaxLineLength);
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>Trims text; null → "".</summary>
        public static string Clean(string text)
        {
            return text == null ? "" : text.Trim();
        }

        /// <summary>Trimmed text, or `fallback` when blank / null.</summary>
        public static string ValueOr(string text, string fallback)
        {
            string clean = Clean(text);
            return clean.Length > 0 ? clean : (fallback ?? "");
        }

        /// <summary>Clips text to `max` characters, ending with "…" when cut (max 1 → "…", max &lt;= 0 → "").</summary>
        public static string Clip(string text, int max)
        {
            string s = text ?? "";
            if (max <= 0) return "";
            if (s.Length <= max) return s;
            if (max == 1) return "\u2026";
            return s.Substring(0, max - 1) + "\u2026";
        }
    }
}
