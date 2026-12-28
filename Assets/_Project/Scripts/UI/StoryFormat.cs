using System;
using System.Globalization;

namespace Underlord.UI
{
    /// <summary>
    /// Pure, engine-free text helpers for the autonomy story tracker (no UnityEngine types, no
    /// Core types): chapter line ("CH 2 · THE FIRST HAND"), objective/detail lines (trimmed),
    /// autonomy line ("Automation: production runs without you — 4 bottles/day"), counter
    /// ("Step 5 of 13") with completion suffix, flash label and the 1.5 s flash countdown.
    ///
    /// Tracker copy itself lives in Underlord.Core.StoryRules.Steps (Sal, T-050); this class
    /// only formats what the step definitions hold and hardcodes no objective text or numbers.
    /// </summary>
    public static class StoryFormat
    {
        public const string Separator = " \u00B7 ";
        public const string AutomationPrefix = "Automation: ";
        public const string FlashNewObjective = "NEW OBJECTIVE";
        public const string FlashArcComplete = "ARC COMPLETE";
        public const float FlashSeconds = 1.5f;
        public const string CompleteSuffix = " \u00B7 complete";
        public const string StepWord = "Step ";
        public const string OfWord = " of ";

        /// <summary>"CH 2 · THE FIRST HAND"; omits "CH N" when chapter &lt; 1, omits the title when empty.</summary>
        public static string ChapterLine(int chapter, string chapterTitle)
        {
            string title = chapterTitle == null ? "" : chapterTitle.Trim().ToUpperInvariant();
            if (chapter < 1)
            {
                return title.Length == 0 ? "" : title;
            }
            string number = "CH " + chapter.ToString(CultureInfo.InvariantCulture);
            return title.Length == 0 ? number : number + Separator + title;
        }

        /// <summary>Objective title, trimmed ("" stays "").</summary>
        public static string ObjectiveLine(string title)
        {
            return title == null ? "" : title.Trim();
        }

        /// <summary>Objective detail, trimmed ("" stays "").</summary>
        public static string DetailLine(string detail)
        {
            return detail == null ? "" : detail.Trim();
        }

        /// <summary>"Automation: {label}"; "" when the step has no autonomy label (e.g. CH 1 setup).</summary>
        public static string AutonomyLine(string autonomyLabel)
        {
            string label = autonomyLabel == null ? "" : autonomyLabel.Trim();
            return label.Length == 0 ? "" : AutomationPrefix + label;
        }

        /// <summary>"Step 5 of 13" (stepNumber clamped to 1..stepCount; "" when stepCount &lt;= 0).</summary>
        public static string CounterLine(int stepNumber, int stepCount)
        {
            if (stepCount <= 0) return "";
            if (stepNumber < 1) stepNumber = 1;
            if (stepNumber > stepCount) stepNumber = stepCount;
            return StepWord + stepNumber.ToString(CultureInfo.InvariantCulture)
                + OfWord + stepCount.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Counter with a " · complete" suffix once the arc is complete.</summary>
        public static string CounterLine(int stepNumber, int stepCount, bool complete)
        {
            string line = CounterLine(stepNumber, stepCount);
            if (line.Length == 0) return "";
            return complete ? line + CompleteSuffix : line;
        }

        /// <summary>Flash word on a step change: "ARC COMPLETE" on the final state, else "NEW OBJECTIVE".</summary>
        public static string FlashLine(bool complete)
        {
            return complete ? FlashArcComplete : FlashNewObjective;
        }

        /// <summary>True while the flash countdown still has time left.</summary>
        public static bool FlashVisible(float remainingSeconds)
        {
            return remainingSeconds > 0f;
        }

        /// <summary>
        /// Counts the flash timer down by deltaSeconds, never below 0. A non-positive / NaN delta
        /// leaves the value unchanged; a NaN / non-positive remaining value becomes 0.
        /// </summary>
        public static float NextFlashRemaining(float remainingSeconds, float deltaSeconds)
        {
            if (!(remainingSeconds > 0f)) return 0f;
            if (float.IsNaN(deltaSeconds) || deltaSeconds <= 0f) return remainingSeconds;
            float next = remainingSeconds - deltaSeconds;
            return next > 0f ? next : 0f;
        }
    }
}
