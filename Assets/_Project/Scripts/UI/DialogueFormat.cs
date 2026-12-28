using System.Globalization;

namespace Underlord.UI
{
    /// <summary>
    /// Pure, engine-free text formatting for the dialogue box (no UnityEngine types; no Core types
    /// needed), so every string is deterministic and unit-testable.
    ///
    /// The UI never decides availability itself: DialogueRunner.IsOptionAvailable supplies the
    /// lock reason (e.g. "Requires Respect 30") and Core supplies failure text for Select()
    /// (e.g. "insufficient dirty cash: need $300, have $0"). This class only lays the strings out
    /// so a locked option is recognisable without colour: the reason is appended in brackets and
    /// the highlighted row carries a "&gt; " marker.
    /// </summary>
    public static class DialogueFormat
    {
        public const int MaxOptions = 4;
        public const string ControlsHint = "[1-4] select \u00B7 [Up/Down] move \u00B7 [Enter/Space] confirm \u00B7 [Esc] leave";
        public const string LockedHintSuffix = " \u00B7 dimmed options show why they are locked";

        /// <summary>Keycap number for the row: "1" .. "4".</summary>
        public static string KeyNumber(int index)
        {
            return (index + 1).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Option row text: "&gt; [1] raw text" when highlighted, "  [2] raw text" otherwise.
        /// Unavailable options get the lock reason appended in brackets: "raw text (Requires Respect 30)".
        /// Empty raw text becomes "(no text)"; an empty lock reason becomes "(Locked)".
        /// </summary>
        public static string OptionLine(int index, string rawText, bool available, string lockReason, bool highlighted)
        {
            string body = rawText == null ? "" : rawText.Trim();
            if (body.Length == 0) body = "(no text)";
            if (!available)
            {
                string reason = lockReason == null ? "" : lockReason.Trim();
                if (reason.Length == 0) reason = "Locked";
                body = body + " (" + reason + ")";
            }
            string marker = highlighted ? "> " : "  ";
            return marker + "[" + KeyNumber(index) + "] " + body;
        }

        /// <summary>Control hint line; adds a note about dimmed options when at least one is locked.</summary>
        public static string HintLine(bool anyLocked)
        {
            return anyLocked ? ControlsHint + LockedHintSuffix : ControlsHint;
        }

        /// <summary>Error line = trimmed runner error ("" hides the error). Non-empty errors keep their wording.</summary>
        public static string ErrorLine(string error)
        {
            return error == null ? "" : error.Trim();
        }
    }
}
