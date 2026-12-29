using System;
using System.Collections.Generic;
using System.Text;

namespace Underlord.Gameplay.WorldUI
{
    /// <summary>
    /// Pure text best-fit for the floating world labels (T-061/T-078 follow-up, docs/notebooks/lux.md "world-label fit").
    /// No UnityEngine dependency on purpose: compiled and exercised by plain dotnet / EditMode tests.
    ///
    /// What it does: trims, collapses whitespace, and — only when the text is longer than the line's character cap —
    /// cuts it back to the last whole word that fits and appends the one-character ellipsis U+2026 ("…"), so the
    /// result is never longer than the cap. A single word longer than the cap is hard-cut at the cap. A dangling
    /// separator word left at the cut ("For Sale —", "… market ·") is dropped too. Short text passes through unchanged
    /// (same string instance when it is already normalised).
    ///
    /// Limits (single source of truth; measured against the WorldLabelStyle defaults):
    ///   FontSize 56, EstimatedGlyphAdvanceFactor 0.05 -> char width = 56 * characterSize * 0.05 metres.
    ///   Shared line budget ~1.9 m, which is the pill's own width (text 32 chars + 2 * 0.16 m padding):
    ///     Title    characterSize 0.022  -> 0.0616 m/char -> 30 chars = 1.85 m   (TitleMaxChars = 30)
    ///     Subtitle characterSize 0.0143 -> 0.0400 m/char -> 44 chars = 1.76 m   (SubtitleMaxChars = 44)
    ///     Pill     characterSize 0.0176 -> 0.0493 m/char -> 32 chars = 1.58 m + 0.32 m padding = 1.90 m
    ///             including the "[E] " prefix -> 36 chars total                       (PillMaxChars = 36)
    ///     AltHint  characterSize 0.0121 -> 0.0339 m/char -> 56 chars = 1.90 m, no padding
    ///             (WorldLabelStyle.AltHintScale 0.55; LawPromptFormat.AltKeysLine is 48) (AltHintMaxChars = 56)
    ///   docs/narrative/world-labels-spec.md §7 (Nadia) states the copy rule "title <= 16, subtitle <= 44,
    ///   pill <= 36 (including [E] )". Subtitle and pill match the geometry; the 16-char title rule is a copy
    ///   guideline and is NOT enforced: 7 of the 37 live scene titles (City_Ashford 22 + City_B 15) are 21-30 chars
    ///   ("For Sale — Pack & Card Shop" 27, "Hardware Store Counter" 22, "For Sale — Red Mesa VIP Lounge" 30,
    ///   "For Sale — Back-Room Card Room" 30, "For Sale — Protection Racket" 28, "For Sale — Vape Kiosk" 21 x2) and
    ///   a 16-char clamp would turn them into "For Sale —…". All 37 live titles fit in 30 and all 37 live subtitles
    ///   (longest 42, "Steady the needle — vent in the green band") fit in 44, so this fit changes no wired label.
    /// </summary>
    public static class WorldLabelFit
    {
        // ---- limits ----
        /// <summary>Max characters of a title line (geometry-derived: 30 * 0.0616 m = 1.85 m; longest live title is 30).</summary>
        public const int TitleMaxChars = 30;
        /// <summary>Max characters of a subtitle line (44 * 0.0400 m = 1.76 m; equals the §7 copy rule; longest live is 42).</summary>
        public const int SubtitleMaxChars = 44;
        /// <summary>Max characters of a whole pill line including the "[E] " prefix (32 text chars + 0.32 m padding = 1.90 m; equals the §7 copy rule).</summary>
        public const int PillMaxChars = 36;
        /// <summary>Max characters of the alt-hint line under the pill (0.55x title size: 0.0339 m/char -> 56 chars = 1.90 m; the checkpoint AltKeysLine is 48).</summary>
        public const int AltHintMaxChars = 56;
        /// <summary>§7 copy-rule title length (a copywriting guideline, deliberately NOT enforced: see the class remarks).</summary>
        public const int CopyRuleTitleMaxChars = 16;
        /// <summary>§7 copy-rule subtitle length (equals <see cref="SubtitleMaxChars"/>).</summary>
        public const int CopyRuleSubtitleMaxChars = 44;
        /// <summary>§7 copy-rule pill length including the "[E] " prefix (equals <see cref="PillMaxChars"/>).</summary>
        public const int CopyRulePillMaxChars = 36;
        /// <summary>Lines <see cref="Wrap"/> produces at most when called with its default line count.</summary>
        public const int DefaultMaxLines = 2;

        /// <summary>The one-character ellipsis U+2026 appended to any text that had to be cut.</summary>
        public const string Ellipsis = "\u2026";
        /// <summary>Key name used by <see cref="Pill"/> when the key argument is null / empty / whitespace.</summary>
        public const string DefaultKey = "E";

        private const char SpaceChar = ' ';
        private static readonly string[] Separators = { "\u00B7", "\u2014", "\u2013", "-", "&", "/", "|", "\u2022" };

        // ===================================================================================== public API

        /// <summary>
        /// Normalise a title line and fit it into <paramref name="maxChars"/> (default <see cref="TitleMaxChars"/>).
        /// Null / whitespace -> "". Never mid-word unless a single word is longer than the cap (then hard-cut with "…").
        /// </summary>
        public static string Title(string text, int maxChars = TitleMaxChars)
        {
            return FitNormalized(Normalize(text), maxChars);
        }

        /// <summary>Normalise a subtitle line and fit it into <paramref name="maxChars"/> (default <see cref="SubtitleMaxChars"/>).</summary>
        public static string Subtitle(string text, int maxChars = SubtitleMaxChars)
        {
            return FitNormalized(Normalize(text), maxChars);
        }

        /// <summary>
        /// Normalise an alt-hint line (the small line under the interact pill, e.g. "[E] Cooperate · [R] Run · [F] Shove ·
        /// [G] Strike") and fit it into <paramref name="maxChars"/> (default <see cref="AltHintMaxChars"/>). Null / whitespace -> "".
        /// </summary>
        public static string AltHint(string text, int maxChars = AltHintMaxChars)
        {
            return FitNormalized(Normalize(text), maxChars);
        }

        /// <summary>
        /// Build the interact pill line "[key] label" (default "[E] label") and fit the label into the remaining room of
        /// <paramref name="maxChars"/> (default <see cref="PillMaxChars"/>, prefix included). The "[E] " prefix is always
        /// preserved; an empty label returns "" (no pill); a null / empty key falls back to "E".
        /// </summary>
        public static string Pill(string key, string label, int maxChars = PillMaxChars)
        {
            string body = Normalize(label);
            if (body.Length == 0) return string.Empty;
            if (maxChars <= 0) return string.Empty;
            string k = Normalize(key);
            if (k.Length == 0) k = DefaultKey;
            string prefix = "[" + k + "] ";
            if (prefix.Length + body.Length <= maxChars) return prefix + body;
            int budget = maxChars - prefix.Length;
            if (budget <= 0) return prefix.TrimEnd(SpaceChar);   // prefix alone still exceeds maxChars: keep "[E]"
            return prefix + FitNormalized(body, budget);
        }

        /// <summary>
        /// Greedy word wrap into at most <paramref name="maxLines"/> lines of at most <paramref name="maxChars"/> characters
        /// each. The last line carries the ellipsis when anything was cut. A single word longer than a line is hard-cut on
        /// its own line with an ellipsis (and skipped to the next word). Returns an empty array for null / whitespace
        /// text or non-positive limits; returns one line when everything fits.
        /// </summary>
        public static string[] Wrap(string text, int maxChars, int maxLines)
        {
            string t = Normalize(text);
            if (t.Length == 0 || maxChars <= 0 || maxLines <= 0) return new string[0];
            if (t.Length <= maxChars) return new string[] { t };
            if (maxLines == 1) return new string[] { FitNormalized(t, maxChars) };

            List<string> lines = new List<string>();
            int pos = 0;
            while (pos < t.Length && lines.Count < maxLines)
            {
                while (pos < t.Length && t[pos] == SpaceChar) pos++;
                if (pos >= t.Length) break;

                int remaining = t.Length - pos;
                if (lines.Count == maxLines - 1 || remaining <= maxChars)
                {
                    lines.Add(FitNormalized(t.Substring(pos), maxChars));   // last allowed line: best-fit the rest
                    break;
                }

                int limit = pos + maxChars;   // t[limit] exists: remaining > maxChars
                if (t[limit] == SpaceChar)
                {
                    lines.Add(t.Substring(pos, maxChars));                   // the whole window ends on a word boundary
                    pos = limit;
                    continue;
                }
                int sp = t.LastIndexOf(SpaceChar, limit - 1, limit - pos);
                if (sp > pos)
                {
                    lines.Add(t.Substring(pos, sp - pos));
                    pos = sp;
                    continue;
                }
                // A single word longer than the line: hard-cut it with an ellipsis and move past the whole word.
                lines.Add(string.Concat(t.Substring(pos, maxChars - 1), Ellipsis));
                int next = t.IndexOf(SpaceChar, pos);
                pos = next < 0 ? t.Length : next + 1;
            }
            return lines.ToArray();
        }

        /// <summary>True when the normalised text is no longer than <paramref name="maxChars"/> (null counts as 0 chars).</summary>
        public static bool Fits(string text, int maxChars)
        {
            return Normalize(text).Length <= maxChars;
        }

        /// <summary>Collapse every whitespace run to one space and trim both ends. Null / whitespace -> "" (never null).</summary>
        public static string Normalize(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            int len = text.Length;
            int start = 0;
            while (start < len && char.IsWhiteSpace(text[start])) start++;
            if (start >= len) return string.Empty;
            int end = len;
            while (end > start && char.IsWhiteSpace(text[end - 1])) end--;

            bool dirty = start != 0 || end != len;
            if (!dirty)
            {
                for (int i = start; i < end; i++)
                {
                    char c = text[i];
                    if (c == SpaceChar)
                    {
                        if (i + 1 >= end || text[i + 1] == SpaceChar) { dirty = true; break; }
                    }
                    else if (char.IsWhiteSpace(c)) { dirty = true; break; }
                }
            }
            if (!dirty) return text;

            StringBuilder sb = new StringBuilder(end - start);
            bool pendingSpace = false;
            for (int i = start; i < end; i++)
            {
                char c = text[i];
                if (char.IsWhiteSpace(c)) { pendingSpace = sb.Length > 0; continue; }
                if (pendingSpace) { sb.Append(SpaceChar); pendingSpace = false; }
                sb.Append(c);
            }
            return sb.ToString();
        }

        /// <summary>
        /// Normalise then fit: the result is <see cref="Normalize"/>(text) when it fits <paramref name="maxChars"/>,
        /// otherwise the longest whole-word prefix that leaves room for the ellipsis (hard-cut for a single longer word).
        /// </summary>
        public static string Fit(string text, int maxChars)
        {
            return FitNormalized(Normalize(text), maxChars);
        }

        // ===================================================================================== internals

        /// <summary>Best-fit of an already-normalised string. Result length is always &lt;= maxChars (or "" when maxChars &lt;= 0).</summary>
        private static string FitNormalized(string t, int maxChars)
        {
            if (maxChars <= 0) return string.Empty;
            if (t.Length <= maxChars) return t;
            if (maxChars == 1) return Ellipsis;

            int budget = maxChars - 1;                 // room left for the ellipsis
            int cut;
            if (t[budget] == SpaceChar)
            {
                cut = budget;                          // the cap lands on a word boundary
            }
            else
            {
                int sp = t.LastIndexOf(SpaceChar, budget - 1);
                if (sp <= 0)
                {
                    // single word longer than the budget: the only case where cutting mid-word is allowed
                    return string.Concat(t.Substring(0, budget), Ellipsis);
                }
                cut = sp;
            }
            while (cut > 0 && t[cut - 1] == SpaceChar) cut--;
            cut = TrimDanglingSeparators(t, cut);
            if (cut <= 0) return Ellipsis;
            return string.Concat(t.Substring(0, cut), Ellipsis);
        }

        /// <summary>Drops standalone separator tokens ("—", "·", "&", ...) left dangling at the end of a truncated prefix.</summary>
        private static int TrimDanglingSeparators(string t, int cut)
        {
            bool changed = true;
            while (changed && cut > 0)
            {
                changed = false;
                int end = cut;
                while (end > 0 && t[end - 1] == SpaceChar) end--;
                for (int s = 0; s < Separators.Length; s++)
                {
                    string sep = Separators[s];
                    int sepStart = end - sep.Length;
                    if (sepStart < 0) continue;
                    if (string.CompareOrdinal(t, sepStart, sep, 0, sep.Length) != 0) continue;
                    if (sepStart > 0 && t[sepStart - 1] != SpaceChar) continue;   // must be a standalone token
                    int newCut = sepStart;
                    while (newCut > 0 && t[newCut - 1] == SpaceChar) newCut--;
                    cut = newCut;
                    changed = true;
                    break;
                }
            }
            return cut;
        }
    }
}
