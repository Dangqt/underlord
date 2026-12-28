namespace Underlord.Gameplay
{
    /// <summary>
    /// HARNESS STUB of the real MinigameDirector (Scripts/Gameplay/Minigames/MinigameDirector.cs,
    /// not compiled here). The Leap 2 interactables only read MinigameDirector.IsActive to hide
    /// their prompt / ignore Interact while a template minigame runs; the stub makes it settable
    /// so tests can flip it.
    /// </summary>
    public static class MinigameDirector
    {
        public static bool IsActive { get; set; }
    }
}
