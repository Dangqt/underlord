namespace Underlord.Gameplay.WorldUI
{
    /// <summary>
    /// Optional companion interface for an <see cref="Underlord.Core.IInteractable"/>: a small secondary hint line
    /// rendered directly under the "[E] ..." interact pill while that prompt is live (e.g. the checkpoint search
    /// "[E] Cooperate · [R] Run · [F] Shove · [G] Strike" — its [R]/[F]/[G] keys are handled by the checkpoint
    /// spawner, not by the IInteractable itself, so the pill alone never tells the player they exist).
    ///
    /// Contract (WorldLabelWidget): polled at the same ~5 Hz cadence as GetPromptText() and immediately on focus
    /// changes; must return "" when there is nothing to show; must be allocation-free in the steady state (return a
    /// constant / cached string, never build text per call). The widget hides the line whenever the interact pill
    /// itself is hidden (out of range, empty prompt, minigame, disabled tag, own body, no viewer).
    /// </summary>
    public interface IInteractAltHint
    {
        /// <summary>Secondary hint line under the pill (plain text, never null; "" = no hint).</summary>
        string AltHintLine { get; }
    }
}
