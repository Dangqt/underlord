using System;

namespace Underlord.UI
{
    /// <summary>
    /// Engine-free copy for the title screen (T-063, UI upgrade). No UnityEngine and no Core
    /// types, so the strings and label rules can be format-checked on their own. TitleScreenUI
    /// only renders these; nothing is hardcoded there.
    ///
    /// Voice: dry, warm, fish-out-of-water Heartland crime (docs/narrative/tone-guide.md).
    /// Legacy uGUI Text has no letter-spacing, so the wordmark and kicker are plain uppercase
    /// strings. Public member names from the first pass (Title, Kicker, Tagline, TaglineLines,
    /// EnterAshford, Continue, Quit, Hint, HintButtonsOnly, Credit, HasSaveLabel, HintFor) are
    /// kept; the copy is the upgraded title pass (THE RETURN hook, A HEARTLAND CRIME STORY,
    /// NEW GAME / CONTINUE, [Enter] Start · [Esc] Quit, v3.3 credit).
    /// </summary>
    public static class TitleFormat
    {
        /// <summary>Wordmark. Shown only when the background art has no painted title (the Ashford dusk key art has none).</summary>
        public const string Title = "UNDERLORD";

        /// <summary>Kicker above the wordmark: what kind of story this is.</summary>
        public const string Kicker = "A HEARTLAND CRIME STORY";

        /// <summary>Subtitle under the wordmark.</summary>
        public const string Subtitle = "THE RETURN";

        /// <summary>One-line hook under the subtitle.</summary>
        public const string Tagline = "Twenty years gone. The corridor is still for sale.";

        /// <summary>Display form of the subtitle + hook: one line each, so the wrapped Text breaks at the line break.</summary>
        public const string TaglineLines = "THE RETURN\nTwenty years gone. The corridor is still for sale.";

        /// <summary>Primary button label on a fresh run.</summary>
        public const string NewGame = "NEW GAME";

        /// <summary>Primary button label on a fresh run (legacy member name, same value as NewGame).</summary>
        public const string EnterAshford = "NEW GAME";

        /// <summary>Primary button label when a save already exists.</summary>
        public const string Continue = "CONTINUE";

        /// <summary>Secondary button label.</summary>
        public const string Quit = "QUIT";

        /// <summary>Bottom hint when clicking / Enter / Space starts the game (Esc quits).</summary>
        public const string Hint = "[Enter] Start · [Esc] Quit";

        /// <summary>Bottom hint when the title can only be left through the buttons (dismissOnAnyKey = false).</summary>
        public const string HintButtonsOnly = "Select NEW GAME to begin · [Esc] Quit";

        /// <summary>Small credit line under the menu.</summary>
        public const string Credit = "UNDERLORD · v3.3 · a Heartland story";

        /// <summary>Primary button label: "CONTINUE" when a save exists, otherwise "NEW GAME".</summary>
        public static string HasSaveLabel(bool hasSave)
        {
            return hasSave ? Continue : EnterAshford;
        }

        /// <summary>Hint line for the current dismissOnAnyKey setting.</summary>
        public static string HintFor(bool dismissOnAnyKey)
        {
            return dismissOnAnyKey ? Hint : HintButtonsOnly;
        }
    }
}
