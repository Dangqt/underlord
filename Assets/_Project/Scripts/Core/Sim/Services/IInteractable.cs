namespace Underlord.Core
{
    /// <summary>
    /// Interaction contract (plan.html section 07): PlayerInteractor raycasts 3 m on the
    /// Interactable layer and calls GetPromptText() / Interact(). Engine-free so Core stays
    /// independent of the engine; Gameplay components (bed, shop NPC, dialogue NPC, still,
    /// sale counter, laundry crate) implement it.
    /// </summary>
    public interface IInteractable
    {
        /// <summary>Short HUD prompt shown while the player looks at this object, e.g. "Sleep".</summary>
        string GetPromptText();

        /// <summary>Runs the interaction. Called on the frame the player presses Interact.</summary>
        void Interact();
    }
}
