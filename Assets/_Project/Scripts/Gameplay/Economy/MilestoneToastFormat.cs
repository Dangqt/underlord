using System;

namespace Underlord.UI
{
    /// <summary>
    /// Pure, engine-free rules for the HUD milestone toast accent (HudToastUI, HUD_Toast at the top
    /// centre). BCL only (namespace Underlord.UI, UL.Gameplay assembly like the other *Format
    /// helpers); no UnityEngine types, EditMode-testable (Tools/WarRoomVerifier fixture
    /// HudPolishTests).
    ///
    /// What counts as a milestone toast (Classify, deterministic + allocation-free ASCII scan):
    ///   Money    the trimmed line starts with '$' followed by at least one digit
    ///            ("$10,000 clean", "$1,000 in the bank"); "Wages paid · $27" is NOT one because the
    ///            line does not start with '$'.
    ///   Respect  the line contains one of the fixed phrases "respect up" / "respect rank" /
    ///            "respect max" / "max respect" / "respect title" / "respect unlocked"
    ///            (plus the "milestone" keyword path: mentions respect + "milestone").
    ///   Rank     the line contains "level up" / "level-up" / "levelup" / "rank up" / "rank-up" /
    ///            "new rank" / "empire level" / "empire rank" / "promoted" / "max level", or the
    ///            trimmed line starts with "Rank <digit>".
    ///   Milestone word: any line containing "milestone" is never Plain: Money when it also starts
    ///            with '$' + digit, Respect when it mentions respect, else Rank.
    ///   Plain    everything else (null, empty, whitespace, crew wage/loyalty notices, frisk lines).
    /// Words are matched case-insensitively over ASCII letters; no culture, no regex, no
    /// string.Split/Trim/ToLower (no allocation). Only the out-of-range / line helpers allocate.
    ///
    /// Styling tokens:
    ///   Accent  #F2B84B gold/amber left accent bar (4 px, HudToastUI.AccentNodeName)
    ///   Title   #FFF0C2 bright warm title colour (replaces the toast tone for milestones;
    ///           contrast on the warm pill over worst-case white = 10.95 : 1, on the plain pill
    ///           12.08 : 1)
    ///   Pill    #1A1206 warm pill background tint (alpha kept from the captured pill colour; the
    ///           title still reads 10.95 : 1 over it)
    ///   Display time: base + MilestoneBonusSeconds (0.8 s); normal toasts unchanged.
    ///   No glyph prefix is added: the legacy built-in font fallback has no guaranteed star glyph
    ///   and a prefix would widen the 900 px pill line for no state gain (the accent bar, title
    ///   colour and extra hold time carry the state, never colour alone — the text still says
    ///   what happened).
    ///
    /// Colours are plain float structs (MilestoneColor) so this file stays free of UnityEngine;
    /// HudToastUI converts them to UnityEngine.Color. NaN / Infinity base seconds fall back to
    /// DefaultSeconds (2.5 s, same fallback as HudToastUI.Show) before the +0.8 s bonus.
    /// </summary>
    public enum MilestoneToastKind
    {
        Plain = 0,
        Money = 1,
        Respect = 2,
        Rank = 3
    }

    /// <summary>Engine-free RGB token (0..1 floats), converted to UnityEngine.Color by HudToastUI.</summary>
    public struct MilestoneColor
    {
        public float R;
        public float G;
        public float B;

        public MilestoneColor(float r, float g, float b)
        {
            R = r;
            G = g;
            B = b;
        }
    }

    public static class MilestoneToastFormat
    {
        /// <summary>Base toast time mirror of HudToastUI.DefaultSeconds (unscaled seconds).</summary>
        public const float DefaultSeconds = 2.5f;
        /// <summary>Extra hold time a milestone toast gets on top of its base seconds (+0.8 s).</summary>
        public const float MilestoneBonusSeconds = 0.8f;
        /// <summary>Gold/amber accent token (#F2B84B).</summary>
        public const string AccentHex = "#F2B84B";
        /// <summary>Bright warm title token (#FFF0C2).</summary>
        public const string TitleHex = "#FFF0C2";
        /// <summary>Warm pill background tint token (#1A1206).</summary>
        public const string PillHex = "#1A1206";

        public static readonly MilestoneColor Accent = new MilestoneColor(0.949020f, 0.721569f, 0.294118f); // #F2B84B
        public static readonly MilestoneColor Title = new MilestoneColor(1.000000f, 0.941176f, 0.760784f);  // #FFF0C2
        public static readonly MilestoneColor PillTint = new MilestoneColor(0.101961f, 0.070588f, 0.023529f); // #1A1206

        // ------------------------------------------------------------------ classification

        /// <summary>True when the toast text should carry the milestone accent (Classify != Plain).</summary>
        public static bool IsMilestone(string text)
        {
            return Classify(text) != MilestoneToastKind.Plain;
        }

        /// <summary>
        /// Deterministic, allocation-free milestone classifier (see the class summary for the exact
        /// rules). Never throws; null/empty/whitespace -> Plain.
        /// </summary>
        public static MilestoneToastKind Classify(string text)
        {
            if (string.IsNullOrEmpty(text)) return MilestoneToastKind.Plain;
            int start = 0;
            int end = text.Length;
            while (start < end && char.IsWhiteSpace(text[start])) start++;
            while (end > start && char.IsWhiteSpace(text[end - 1])) end--;
            if (start >= end) return MilestoneToastKind.Plain;

            if (ContainsAscii(text, start, end, "milestone"))
            {
                if (StartsWithMoney(text, start, end)) return MilestoneToastKind.Money;
                if (ContainsAscii(text, start, end, "respect")) return MilestoneToastKind.Respect;
                return MilestoneToastKind.Rank;
            }
            if (StartsWithMoney(text, start, end)) return MilestoneToastKind.Money;
            if (IsRespectMilestone(text, start, end)) return MilestoneToastKind.Respect;
            if (IsRankMilestone(text, start, end)) return MilestoneToastKind.Rank;
            return MilestoneToastKind.Plain;
        }

        // ------------------------------------------------------------------ timing + style tokens

        /// <summary>
        /// Display seconds for a toast: the base seconds for a normal toast (unchanged), base +
        /// MilestoneBonusSeconds for a milestone. NaN / Infinity / &lt;= 0 base falls back to
        /// DefaultSeconds first (same fallback as HudToastUI.Show), then adds the bonus.
        /// </summary>
        public static float DisplaySeconds(float baseSeconds, bool milestone)
        {
            float b = baseSeconds;
            if (float.IsNaN(b) || float.IsInfinity(b) || b <= 0f) b = DefaultSeconds;
            return milestone ? b + MilestoneBonusSeconds : b;
        }

        /// <summary>Title colour: the gold-bright Title token for a milestone, else the caller's base colour.</summary>
        public static MilestoneColor TitleOf(MilestoneColor baseColor, bool milestone)
        {
            return milestone ? Title : baseColor;
        }

        /// <summary>Pill background RGB: the warm PillTint for a milestone, else the caller's base colour (alpha is handled by the caller).</summary>
        public static MilestoneColor PillOf(MilestoneColor baseColor, bool milestone)
        {
            return milestone ? PillTint : baseColor;
        }

        // ------------------------------------------------------------------ allocation-free scanning

        private static bool StartsWithMoney(string text, int start, int end)
        {
            if (start >= end || text[start] != '$') return false;
            for (int i = start + 1; i < end; i++)
            {
                char c = text[i];
                if (c >= '0' && c <= '9') return true;
            }
            return false;
        }

        private static bool IsRespectMilestone(string text, int start, int end)
        {
            if (!ContainsAscii(text, start, end, "respect")) return false;
            if (ContainsAscii(text, start, end, "respect up")) return true;
            if (ContainsAscii(text, start, end, "respect rank")) return true;
            if (ContainsAscii(text, start, end, "respect max")) return true;
            if (ContainsAscii(text, start, end, "max respect")) return true;
            if (ContainsAscii(text, start, end, "respect title")) return true;
            if (ContainsAscii(text, start, end, "respect unlocked")) return true;
            return false;
        }

        private static bool IsRankMilestone(string text, int start, int end)
        {
            if (ContainsAscii(text, start, end, "level up")) return true;
            if (ContainsAscii(text, start, end, "level-up")) return true;
            if (ContainsAscii(text, start, end, "levelup")) return true;
            if (ContainsAscii(text, start, end, "rank up")) return true;
            if (ContainsAscii(text, start, end, "rank-up")) return true;
            if (ContainsAscii(text, start, end, "new rank")) return true;
            if (ContainsAscii(text, start, end, "empire level")) return true;
            if (ContainsAscii(text, start, end, "empire rank")) return true;
            if (ContainsAscii(text, start, end, "promoted")) return true;
            if (ContainsAscii(text, start, end, "max level")) return true;
            // "Rank 2 — Made Man": trimmed line starts with "rank " followed by a digit.
            if (end - start >= 6
                && (text[start] == 'r' || text[start] == 'R')
                && (text[start + 1] == 'a' || text[start + 1] == 'A')
                && (text[start + 2] == 'n' || text[start + 2] == 'N')
                && (text[start + 3] == 'k' || text[start + 3] == 'K')
                && text[start + 4] == ' '
                && text[start + 5] >= '0' && text[start + 5] <= '9') return true;
            return false;
        }

        /// <summary>ASCII case-insensitive substring search over text[start..end) for a lowercase ASCII needle. No allocation.</summary>
        private static bool ContainsAscii(string text, int start, int end, string needle)
        {
            int n = needle.Length;
            if (n == 0 || end - start < n) return false;
            int last = end - n;
            for (int i = start; i <= last; i++)
            {
                int j = 0;
                while (j < n)
                {
                    char a = text[i + j];
                    if (a >= 'A' && a <= 'Z') a = (char)(a + 32);
                    if (a != needle[j]) break;
                    j++;
                }
                if (j == n) return true;
            }
            return false;
        }
    }
}
