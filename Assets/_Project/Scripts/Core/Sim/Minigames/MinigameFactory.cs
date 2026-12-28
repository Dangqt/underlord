using System;

namespace Underlord.Core.Minigames
{
    /// <summary>
    /// Creates the runnable implementation for a template or a catalogue def. Pure allocation:
    /// the returned instance is idle until <c>Begin(def, seed)</c> is called.
    /// </summary>
    public static class MinigameFactory
    {
        /// <summary>New instance for a template (TimingBar → TimingBarMinigame, …). Unknown template → ArgumentOutOfRangeException.</summary>
        public static IMinigame Create(MinigameTemplate template)
        {
            switch (template)
            {
                case MinigameTemplate.TimingBar:
                    return new TimingBarMinigame();
                case MinigameTemplate.HoldFill:
                    return new HoldFillMinigame();
                case MinigameTemplate.ClickSort:
                    return new ClickSortMinigame();
                case MinigameTemplate.SpotTheTell:
                    return new SpotTheTellMinigame();
                default:
                    throw new ArgumentOutOfRangeException("template", template, "unknown minigame template");
            }
        }

        /// <summary>New instance matching the def's template. Null def → ArgumentNullException.</summary>
        public static IMinigame Create(MinigameDef def)
        {
            if (def == null) throw new ArgumentNullException("def");
            return Create(def.Template);
        }
    }
}
