using System;
using System.Globalization;

namespace Underlord.UI
{
    /// <summary>
    /// Phase 4 — pure copy / number formatting for the F9 Dev / Lighting Probe overlay
    /// (DevProbeOverlay, UL.UI, debug only). Engine-free so the header, labels and feedback lines
    /// are testable under dotnet (Tools/HandsVerifier TestsPhase4Ui.cs +
    /// Tests/EditMode/LoadingScreenFormatTests.cs).
    ///
    /// Overlay header (hud-spec § 31.5): "DEV · t=0.30 · 08:00 · $1,240"
    ///   t = the DayNightLightingRig's current TimeOfDay01 (0..1; 0.30 = ReferenceTime, dusk)
    ///   hour = GameClock.HourOf(tickIndex, cfg) as "08:00"
    ///   cash = clean cash as "$1,240"
    /// Keys listed: [1] 0.00 midnight · [2] 0.30 dusk · [3] 0.55 noon · [0/R] clock follow ·
    ///              [C] +$1,000 clean (test) · [P] screenshot · [F9] show / hide.
    /// The three calibration times mirror DayNightLightingRig.ApplyAll: MidnightTime 0.0,
    /// DuskTime 0.30 (DayNightLightingRig.ReferenceTime — verified in the editor-side rig source;
    /// the overlay itself passes DayNightLightingRig.ReferenceTime to ApplyAll for [2]) and
    /// NoonTime 0.55. Nothing here touches the engine or Core.
    /// </summary>
    public static class DevProbeFormat
    {
        public const int MaxLineLength = 64;
        public const string Prefix = "DEV";

        public const float MidnightTime = 0f;
        public const float DuskTime = 0.30f;
        public const float NoonTime = 0.55f;
        public const int TestCash = 1000;

        public const string KeysLighting = "[F9] hide · [0/R] clock · [1] 0.00 · [2] 0.30 · [3] 0.55";
        public const string KeysActions = "[C] +$1,000 clean (test) · [P] screenshot";
        public const string StatusReady = "Ready.";
        public const string NoGameLine = "no game — start a run first";
        public const string ResumeFeedback = "Lighting follows the game clock again";
        public const string ScreenshotFailedLine = "screenshot failed";
        public const string ShotFolderName = "Underlord";
        public const string ShotFilePrefix = "probe_runtime_";
        public const string ShotFileSuffix = ".png";

        /// <summary>Normalised time clamped to 0..1 (NaN / negative -> 0).</summary>
        public static float ClampTime(float t)
        {
            if (float.IsNaN(t) || t <= 0f) return 0f;
            if (t >= 1f) return 1f;
            return t;
        }

        /// <summary>"0.30" (two decimals, invariant culture).</summary>
        public static string TimeLabel(float t)
        {
            return ClampTime(t).ToString("0.00", CultureInfo.InvariantCulture);
        }

        /// <summary>"midnight" (0.00) / "dusk" (0.30) / "noon" (0.55) / "custom" (±0.005 tolerance).</summary>
        public static string TimeName(float t)
        {
            float c = ClampTime(t);
            if (Math.Abs(c - MidnightTime) < 0.005f) return "midnight";
            if (Math.Abs(c - DuskTime) < 0.005f) return "dusk";
            if (Math.Abs(c - NoonTime) < 0.005f) return "noon";
            return "custom";
        }

        /// <summary>"08:00" for hour 8 (wraps 24).</summary>
        public static string HourLabel(int hour)
        {
            int h = ((hour % 24) + 24) % 24;
            return h.ToString("00", CultureInfo.InvariantCulture) + ":00";
        }

        /// <summary>"$1,240" / "-$50" (invariant grouping).</summary>
        public static string Money(int amount)
        {
            long a = amount;
            string sign = a < 0 ? "-" : "";
            if (a < 0) a = -a;
            return sign + "$" + a.ToString("N0", CultureInfo.InvariantCulture);
        }

        /// <summary>"DEV · t=0.30 · 08:00 · $1,240" (header line).</summary>
        public static string Header(float t, int hour, int cleanCash)
        {
            return Prefix + " · t=" + TimeLabel(t) + " · " + HourLabel(hour) + " · " + Money(cleanCash);
        }

        /// <summary>"DayNight t = 0.30 (dusk) — forced" / "… — clock".</summary>
        public static string RigLine(float t, bool forced)
        {
            return "DayNight t = " + TimeLabel(t) + " (" + TimeName(t) + ") — " + (forced ? "forced" : "clock");
        }

        /// <summary>Feedback after [1]/[2]/[3]: "Lighting forced: t = 0.30 (dusk)".</summary>
        public static string TimeFeedback(float t)
        {
            return "Lighting forced: t = " + TimeLabel(t) + " (" + TimeName(t) + ")";
        }

        /// <summary>Feedback after [C]/[4]: "+$1,000 clean (test) — clean $2,240".</summary>
        public static string CashFeedback(int added, int cleanAfter)
        {
            return "+" + Money(added) + " clean (test) — clean " + Money(cleanAfter);
        }

        /// <summary>"probe_runtime_1.png" (index < 1 -> 1).</summary>
        public static string ScreenshotName(int index)
        {
            int n = index < 1 ? 1 : index;
            return ShotFilePrefix + n.ToString(CultureInfo.InvariantCulture) + ShotFileSuffix;
        }

        /// <summary>"&lt;persistentDataPath&gt;/Underlord/probe_runtime_1.png" (forward slashes; no double slash).</summary>
        public static string ScreenshotPath(string persistentDataPath, int index)
        {
            string dir = (persistentDataPath ?? "").TrimEnd('/', '\\');
            string folder = ShotFolderName;
            if (dir.Length == 0) return folder + "/" + ScreenshotName(index);
            return dir.Replace('\\', '/') + "/" + folder + "/" + ScreenshotName(index);
        }

        /// <summary>Feedback after [P]/[5]: "Screenshot saved: probe_runtime_1.png" (file name only; the full path is logged).</summary>
        public static string ScreenshotFeedback(string fileName)
        {
            return "Screenshot saved: " + (fileName ?? "");
        }
    }
}
