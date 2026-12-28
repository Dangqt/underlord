using System;

namespace Underlord.UI
{
    /// <summary>Visual tone of a confirm request: Normal (cream rows) or Danger (red Confirm label).</summary>
    public enum ConfirmTone
    {
        Normal = 0,
        Danger = 1
    }

    /// <summary>
    /// One confirm-popup request: the copy, the danger flag and the callback to run once when the
    /// player confirms. Pure data (no UnityEngine, no Core types) so EditMode tests and the
    /// engine-free verifiers can build and inspect requests.
    /// </summary>
    public struct ConfirmRequest
    {
        public string title;
        public string message;
        public string confirmLabel;
        public string cancelLabel;
        /// <summary>True for destructive actions: default selection = Cancel, Confirm label red.</summary>
        public bool danger;
        /// <summary>Run once after the modal closes when the player confirms (never on cancel / disable).</summary>
        public Action onConfirm;
    }

    /// <summary>
    /// Engine-free copy + row rules for the reusable confirm popup (T-56, Phase 2 "Confirm Popups"
    /// of the System layer). Pure BCL, namespace Underlord.UI, assembly UL.Gameplay (like the other
    /// *Format helpers, so EditMode tests can reference it). No UnityEngine, no Core types.
    ///
    /// Two rows, fixed order:
    ///   0 Cancel   (id "cancel",  node CONFIRM_Cancel)
    ///   1 Confirm  (id "confirm", node CONFIRM_Confirm)
    /// Default selection: Cancel for destructive requests (danger: true), Confirm otherwise.
    /// Row text: "> Cancel" on the selected row, "Cancel" otherwise.
    /// Hint: "[W/S] choose · [Enter] confirm · [Esc] cancel".
    /// Copy is trimmed and clipped: title 48, message 120, button labels 18 characters
    /// (ending with "…" when cut). Empty title / labels fall back to "Confirm" / "Confirm" /
    /// "Cancel"; a null message is "".
    /// </summary>
    public static class ConfirmFormat
    {
        public const int RowCount = 2;
        public const int CancelIndex = 0;
        public const int ConfirmIndex = 1;

        public const string CancelRowId = "cancel";
        public const string ConfirmRowId = "confirm";
        public const string CancelRowNode = "CONFIRM_Cancel";
        public const string ConfirmRowNode = "CONFIRM_Confirm";
        public const string RowSuffixLabel = "_Label";
        public const string RowSuffixSelect = "_Select";

        public const string DefaultTitle = "Confirm";
        public const string DefaultConfirmLabel = "Confirm";
        public const string DefaultCancelLabel = "Cancel";
        public const string Hint = "[W/S] choose · [Enter] confirm · [Esc] cancel";

        public const int TitleMaxChars = 48;
        public const int MessageMaxChars = 120;
        public const int ButtonMaxChars = 18;
        public const string Ellipsis = "\u2026";

        // ------------------------------------------------------------------ request

        /// <summary>
        /// Builds a normalised request: title / confirmLabel default to "Confirm", cancelLabel to
        /// "Cancel" when blank; all text trimmed + clipped; the callback and danger flag are kept.
        /// </summary>
        public static ConfirmRequest Make(string title, string message, string confirmLabel, Action onConfirm,
            bool danger = false, string cancelLabel = DefaultCancelLabel)
        {
            ConfirmRequest r = new ConfirmRequest();
            r.title = Clip(ValueOr(title, DefaultTitle), TitleMaxChars);
            r.message = Clip(Clean(message), MessageMaxChars);
            r.confirmLabel = Clip(ValueOr(confirmLabel, DefaultConfirmLabel), ButtonMaxChars);
            r.cancelLabel = Clip(ValueOr(cancelLabel, DefaultCancelLabel), ButtonMaxChars);
            r.danger = danger;
            r.onConfirm = onConfirm;
            return r;
        }

        // ------------------------------------------------------------------ copy accessors

        /// <summary>Popup title, clipped to TitleMaxChars; empty/null request -> "Confirm".</summary>
        public static string Title(ConfirmRequest request)
        {
            return Clip(ValueOr(request.title, DefaultTitle), TitleMaxChars);
        }

        /// <summary>Popup message, clipped to MessageMaxChars ("" when empty).</summary>
        public static string Message(ConfirmRequest request)
        {
            return Clip(Clean(request.message), MessageMaxChars);
        }

        /// <summary>Confirm button label ("Confirm" when blank), clipped to ButtonMaxChars.</summary>
        public static string ConfirmLabel(ConfirmRequest request)
        {
            return Clip(ValueOr(request.confirmLabel, DefaultConfirmLabel), ButtonMaxChars);
        }

        /// <summary>Cancel button label ("Cancel" when blank), clipped to ButtonMaxChars.</summary>
        public static string CancelLabel(ConfirmRequest request)
        {
            return Clip(ValueOr(request.cancelLabel, DefaultCancelLabel), ButtonMaxChars);
        }

        /// <summary>Row label for index 0 (Cancel) / 1 (Confirm); other indexes -> "".</summary>
        public static string RowLabel(ConfirmRequest request, int index)
        {
            if (index == CancelIndex) return CancelLabel(request);
            if (index == ConfirmIndex) return ConfirmLabel(request);
            return "";
        }

        /// <summary>Row line: "&gt; Cancel" on the selected row, "Cancel" otherwise; "" out of range.</summary>
        public static string RowText(ConfirmRequest request, int index, bool selected)
        {
            string label = RowLabel(request, index);
            if (label.Length == 0) return "";
            return (selected ? "> " : "") + label;
        }

        // ------------------------------------------------------------------ row tables (prefab / node names)

        /// <summary>Row id: 0 "cancel", 1 "confirm", else "".</summary>
        public static string RowId(int index)
        {
            if (index == CancelIndex) return CancelRowId;
            if (index == ConfirmIndex) return ConfirmRowId;
            return "";
        }

        /// <summary>Prefab / runtime node name: 0 "CONFIRM_Cancel", 1 "CONFIRM_Confirm", else "".</summary>
        public static string RowNodeName(int index)
        {
            if (index == CancelIndex) return CancelRowNode;
            if (index == ConfirmIndex) return ConfirmRowNode;
            return "";
        }

        /// <summary>Row label node name (RowNodeName + "_Label").</summary>
        public static string RowLabelNodeName(int index)
        {
            string node = RowNodeName(index);
            return node.Length == 0 ? "" : node + RowSuffixLabel;
        }

        /// <summary>Selection outline node name (RowNodeName + "_Select").</summary>
        public static string RowSelectNodeName(int index)
        {
            string node = RowNodeName(index);
            return node.Length == 0 ? "" : node + RowSuffixSelect;
        }

        // ------------------------------------------------------------------ selection / tone

        /// <summary>Default selected row: Cancel (0) for destructive requests, Confirm (1) otherwise.</summary>
        public static int DefaultIndex(bool danger)
        {
            return danger ? CancelIndex : ConfirmIndex;
        }

        /// <summary>Default selected row for a request (see DefaultIndex).</summary>
        public static int DefaultSelected(ConfirmRequest request)
        {
            return DefaultIndex(request.danger);
        }

        /// <summary>Wraps the selection by delta within the two rows (0 Cancel, 1 Confirm).</summary>
        public static int NextIndex(int current, int delta)
        {
            int m = (current + delta) % RowCount;
            return m < 0 ? m + RowCount : m;
        }

        /// <summary>True when the index is the Confirm row (1).</summary>
        public static bool IsConfirmRow(int index)
        {
            return index == ConfirmIndex;
        }

        /// <summary>True when the index is the Cancel row (0).</summary>
        public static bool IsCancelRow(int index)
        {
            return index == CancelIndex;
        }

        /// <summary>Tone of a request: Danger when danger is true, Normal otherwise.</summary>
        public static ConfirmTone ToneOf(bool danger)
        {
            return danger ? ConfirmTone.Danger : ConfirmTone.Normal;
        }

        /// <summary>Tone of a request (see ToneOf(bool)).</summary>
        public static ConfirmTone ToneOf(ConfirmRequest request)
        {
            return ToneOf(request.danger);
        }

        // ------------------------------------------------------------------ text helpers

        /// <summary>Trims text; null -> "".</summary>
        public static string Clean(string text)
        {
            return text == null ? "" : text.Trim();
        }

        /// <summary>Trimmed text, or `fallback` when blank/null.</summary>
        public static string ValueOr(string text, string fallback)
        {
            string clean = Clean(text);
            return clean.Length > 0 ? clean : (fallback ?? "");
        }

        /// <summary>Clips text to `max` characters, ending with "…" when cut (max 1 -> "…", max &lt;= 0 -> "").</summary>
        public static string Clip(string text, int max)
        {
            string s = text ?? "";
            if (max <= 0) return "";
            if (s.Length <= max) return s;
            if (max == 1) return Ellipsis;
            return s.Substring(0, max - 1) + Ellipsis;
        }
    }
}
