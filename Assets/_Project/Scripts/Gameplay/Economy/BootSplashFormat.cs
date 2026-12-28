using System;

namespace Underlord.UI
{
    /// <summary>
    /// Phase 4 — pure copy + timing for the Boot / Splash sequence (BootSplashUI, UL.UI, screen
    /// id "boot_splash", System layer). Engine-free (BCL only; wordmark copy is reused from
    /// TitleFormat so the title and the boot card can never drift) — tested by
    /// Tools/HandsVerifier (TestsPhase4Ui.cs) and Tests/EditMode/LoadingScreenFormatTests.cs.
    ///
    /// Two cards, 2.4 s total of unscaled time, each card at least 1.0 s:
    ///   card 0  wordmark   UNDERLORD / A HEARTLAND CRIME STORY / "Loading…"
    ///   card 1  notices    BEFORE YOU START / autosave notice / content note
    /// Persistent bottom hint: "[Enter] Continue". Enter / Space / Esc / click skips the whole
    /// sequence immediately (first press finishes -> title). Every line is ≤ 64 characters.
    /// </summary>
    public static class BootSplashFormat
    {
        public const int MaxLineLength = 64;

        // wordmark copy comes straight from TitleFormat (single source).
        public const string Title = TitleFormat.Title;          // "UNDERLORD"
        public const string Kicker = TitleFormat.Kicker;        // "A HEARTLAND CRIME STORY"

        public const string LoadingLine = "Loading…";
        public const string Hint = "[Enter] Continue";

        public const string NoticeHead = "BEFORE YOU START";
        public const string NoticeAutosave = "Autosave: your run saves at the motel bed and on a new day.";
        public const string NoticeContentLine1 = "Content note: crime, addiction and violence";
        public const string NoticeContentLine2 = "are themes of this story.";
        public const string NoticeContent = NoticeContentLine1 + "\n" + NoticeContentLine2;

        public const float Card1Seconds = 1.3f;
        public const float Card2Seconds = 1.1f;
        public const float TotalSeconds = 2.4f;
        public const float MinCardSeconds = 1.0f;
        public const int CardCount = 2;
        public const int CardWordmark = 0;
        public const int CardNotices = 1;

        /// <summary>Card index for the elapsed unscaled time: 0 until Card1Seconds, then 1 (NaN / negative -> 0).</summary>
        public static int CardAt(float elapsedSeconds)
        {
            if (float.IsNaN(elapsedSeconds) || elapsedSeconds < Card1Seconds) return CardWordmark;
            return CardNotices;
        }

        /// <summary>Elapsed time at which the card starts (0 or Card1Seconds).</summary>
        public static float CardStart(int card)
        {
            return card >= CardNotices ? Card1Seconds : 0f;
        }

        /// <summary>How long the card is shown (Card1Seconds / Card2Seconds).</summary>
        public static float CardDuration(int card)
        {
            return card == CardNotices ? Card2Seconds : Card1Seconds;
        }

        /// <summary>Every copy line of the splash card set (tests: all non-empty and ≤ 64 chars; NoticeContent splits on '\n').</summary>
        public static string[] AllLines()
        {
            return new[]
            {
                Title, Kicker, LoadingLine, Hint, NoticeHead, NoticeAutosave, NoticeContentLine1, NoticeContentLine2
            };
        }
    }
}
