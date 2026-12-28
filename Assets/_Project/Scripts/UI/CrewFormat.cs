using System;
using System.Globalization;

namespace Underlord.UI
{
    /// <summary>
    /// Engine-free copy + rules for the L2 crew UI (T/L2-08; docs/narrative/hud-spec.md section 20,
    /// docs/narrative/level2-botanicals.md): loyalty bands, crew-page row lines, the band bar
    /// fraction, the unpaid/slowing warning line and the wage-notice toast texts + their colour
    /// tone. No UnityEngine, no Core types — pure primitives so it can be format-checked alone.
    ///
    /// Bands (hud-spec section 20.2 / level2-botanicals.md): Devoted 80-100, Steady 60-79,
    /// Restless 30-59, Mutinous 1-29, Gone 0. Below the low-loyalty threshold (30) output is
    /// halved (Core: CrewRules.crewLowLoyaltyThreshold); at 0 on two consecutive daily check-ins
    /// the hand quits (Core: CrewRules.QuitCheckIns). These are copy-level constants that mirror
    /// Core's defaults (crewStartLoyalty 60, crewPaidLoyaltyGain 1, crewUnpaidLoyaltyPenalty 8);
    /// the numbers the page shows always come from GameManager, never from here.
    /// Never colour-only: every band, wage and warning is a written word/number.
    /// </summary>
    public static class CrewFormat
    {
        // ---- crew page copy ----
        public const string Title = "CREW";
        public const string EmptyLine = "No crew yet — recruit Darlene at the Rusty Spur, Rosa behind the motel.";
        public const string Hint = "C — close crew";

        /// <summary>Row slots the page provides (PHONE_Crew_Row_1..4); extra hired hands are beyond the cap.</summary>
        public const int MaxRows = 4;

        // ---- band thresholds (loyalty 0..100) ----
        public const int DevotedMin = 80;
        public const int SteadyMin = 60;
        public const int RestlessMin = 30;
        public const int MutinousMin = 1;
        public const int LowLoyaltyThreshold = 30;

        public const string Devoted = "Devoted";
        public const string Steady = "Steady";
        public const string Restless = "Restless";
        public const string Mutinous = "Mutinous";
        public const string Gone = "Gone";

        /// <summary>Colour tone of a crew element (mapped to Unity colours by the page / toast).</summary>
        public enum CrewTone
        {
            None = 0,
            Cream = 1,
            Amber = 2,
            Red = 3
        }

        /// <summary>What kind of crew notice a toast is (chooses its tone).</summary>
        public enum CrewToast
        {
            None = 0,
            Paid = 1,
            Unpaid = 2,
            LoyaltyDrop = 3,
            Slowing = 4,
            Quit = 5
        }

        // ------------------------------------------------------------------ loyalty bands

        /// <summary>Band label: Devoted 80-100, Steady 60-79, Restless 30-59, Mutinous 1-29, Gone 0 (or less).</summary>
        public static string BandLabel(int loyalty)
        {
            if (loyalty >= DevotedMin) return Devoted;
            if (loyalty >= SteadyMin) return Steady;
            if (loyalty >= RestlessMin) return Restless;
            if (loyalty >= MutinousMin) return Mutinous;
            return Gone;
        }

        /// <summary>Band colour tone: Devoted amber, Steady cream, Restless amber, Mutinous red, Gone red.</summary>
        public static CrewTone BandTone(int loyalty)
        {
            if (loyalty >= DevotedMin) return CrewTone.Amber;
            if (loyalty >= SteadyMin) return CrewTone.Cream;
            if (loyalty >= RestlessMin) return CrewTone.Amber;
            return CrewTone.Red;
        }

        /// <summary>Loyalty bar fill fraction 0..1 (loyalty / 100, clamped; NaN → 0).</summary>
        public static float BarFraction(int loyalty)
        {
            if (loyalty <= 0) return 0f;
            if (loyalty >= 100) return 1f;
            return loyalty / 100f;
        }

        // ------------------------------------------------------------------ crew page rows

        /// <summary>
        /// Role word for a crew row, keyed by the underling id (the underlink data has no role
        /// field). Unknown ids get "" so RowName falls back to the bare display name.
        /// </summary>
        public static string RoleFor(string underlingId)
        {
            switch (underlingId)
            {
                case "darlene": return "Back room";
                case "rosa": return "Botanist";
                default: return "";
            }
        }

        /// <summary>"Rosa · Botanist" — display name and role; tolerates either being empty.</summary>
        public static string RowName(string displayName, string role)
        {
            string n = (displayName ?? "").Trim();
            string r = (role ?? "").Trim();
            if (n.Length == 0) return r;
            if (r.Length == 0) return n;
            return n + " · " + r;
        }

        /// <summary>"Loyalty 64 · Steady" (loyalty clamped to 0..100 for the number shown).</summary>
        public static string RowLoyalty(int loyalty)
        {
            int shown = loyalty;
            if (shown < 0) shown = 0;
            if (shown > 100) shown = 100;
            return "Loyalty " + shown.ToString(CultureInfo.InvariantCulture) + " · " + BandLabel(loyalty);
        }

        /// <summary>
        /// "$15/day" when paid up; "$15/day · UNPAID 2 d" while days are unpaid; "No wage" for a
        /// wage-free helper (wage 0 or less).
        /// </summary>
        public static string RowWage(int wage, int daysUnpaid)
        {
            string baseLine = wage > 0 ? "$" + wage.ToString(CultureInfo.InvariantCulture) + "/day" : "No wage";
            if (daysUnpaid <= 0) return baseLine;
            return baseLine + " · UNPAID " + daysUnpaid.ToString(CultureInfo.InvariantCulture) + " d";
        }

        /// <summary>
        /// Warning line for the row ("" when everything is fine):
        ///   paid up + loyalty >= 30           -> ""
        ///   paid up + loyalty <  30           -> "Output halved — pay up"
        ///   unpaid N days + loyalty >= 30     -> "Unpaid N day(s)"
        ///   unpaid N days + loyalty <  30     -> "Unpaid N day(s) · output halved"
        /// Red tone whenever the line is non-empty.
        /// </summary>
        public static string WarningLine(int daysUnpaid, int loyalty)
        {
            bool slow = loyalty < LowLoyaltyThreshold;
            string unpaid = daysUnpaid > 0
                ? "Unpaid " + daysUnpaid.ToString(CultureInfo.InvariantCulture) + (daysUnpaid == 1 ? " day" : " days")
                : "";
            if (slow && unpaid.Length > 0) return unpaid + " · output halved";
            if (slow) return "Output halved — pay up";
            return unpaid;
        }

        /// <summary>Tone for the warning line: Red when there is a warning, None when the line is empty.</summary>
        public static CrewTone WarningTone(int daysUnpaid, int loyalty)
        {
            return WarningLine(daysUnpaid, loyalty).Length > 0 ? CrewTone.Red : CrewTone.None;
        }

        // ------------------------------------------------------------------ wage / loyalty toasts

        /// <summary>"Wages paid · $27" (total clean dollars paid for the day).</summary>
        public static string ToastWagesPaid(int totalClean)
        {
            int total = totalClean < 0 ? 0 : totalClean;
            return "Wages paid · $" + total.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>"Wages unpaid — crew loyalty is slipping" (rollover could not cover the wage bill).</summary>
        public static string ToastWagesUnpaid()
        {
            return "Wages unpaid — crew loyalty is slipping";
        }

        /// <summary>"Darlene unpaid — loyalty -8 (Restless 44)". <paramref name="drop"/> is the loyalty lost this payday.</summary>
        public static string ToastLoyaltyDrop(string name, int drop, int loyalty)
        {
            string n = (name ?? "").Trim();
            if (n.Length == 0) n = "Crew";
            int d = drop < 0 ? 0 : drop;
            int shown = loyalty < 0 ? 0 : (loyalty > 100 ? 100 : loyalty);
            return n + " unpaid — loyalty -" + d.ToString(CultureInfo.InvariantCulture) + " (" + BandLabel(loyalty) + " " + shown.ToString(CultureInfo.InvariantCulture) + ")";
        }

        /// <summary>"Darlene is Mutinous (loyalty 24) — output halved" (loyalty crossed below 30).</summary>
        public static string ToastSlowing(string name, int loyalty)
        {
            string n = (name ?? "").Trim();
            if (n.Length == 0) n = "Crew";
            int shown = loyalty < 0 ? 0 : (loyalty > 100 ? 100 : loyalty);
            return n + " is " + BandLabel(loyalty) + " (loyalty " + shown.ToString(CultureInfo.InvariantCulture) + ") — output halved";
        }

        /// <summary>"Darlene walked out (loyalty 0) — output stopped" (roster lost the hand).</summary>
        public static string ToastQuit(string name)
        {
            string n = (name ?? "").Trim();
            if (n.Length == 0) n = "Crew";
            return n + " walked out (loyalty 0) — output stopped";
        }

        /// <summary>Tone for a crew notice: Paid cream; Unpaid / Slowing / Quit red; LoyaltyDrop red below 30 else amber.</summary>
        public static CrewTone ToastTone(CrewToast kind, int loyalty)
        {
            switch (kind)
            {
                case CrewToast.Paid: return CrewTone.Cream;
                case CrewToast.Unpaid: return CrewTone.Red;
                case CrewToast.Slowing: return CrewTone.Red;
                case CrewToast.Quit: return CrewTone.Red;
                case CrewToast.LoyaltyDrop: return loyalty < LowLoyaltyThreshold ? CrewTone.Red : CrewTone.Amber;
                default: return CrewTone.None;
            }
        }
    }
}
