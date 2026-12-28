namespace Underlord.Gameplay
{
    /// <summary>
    /// What the mixing minigame asks the player to do next (HUD keycap selection):
    ///   LoadBase -> "LOAD BASE"  (Interact / E; also MixStation.GetPromptText())
    ///   Pour     -> "POUR"       (hold Pour / X; minigame HUD only — GetPromptText() returns "" so the generic [E] prompt is not doubled)
    ///   Shake    -> "SHAKE"      (press Shake / S; minigame HUD only — GetPromptText() returns ""; legacy Interact also begins/locks)
    ///   Collect  -> "COLLECT"    (Interact / E; also MixStation.GetPromptText())
    /// None only when the station has no GameManager context.
    /// </summary>
    public enum MixPrompt
    {
        None = 0,
        LoadBase = 1,
        Pour = 2,
        Shake = 3,
        Collect = 4
    }
}
