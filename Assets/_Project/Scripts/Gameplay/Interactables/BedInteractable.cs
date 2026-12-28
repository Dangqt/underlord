using Underlord.Core;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Motel bed (plan.html §01 / §03): prompt "Sleep until 07:00 — save". Interact() calls
    /// GameManager.Sleep(), which advances every tick to the next 07:00 (simulating the world
    /// and raising the usual events) and then saves. No gameplay state is held here: the bed
    /// only reports what the last call did (LastTicksSlept / LastError) for tests and feedback.
    /// Put it on the motel bed collider (Interactable layer) - anchor Motel_Bed.
    /// </summary>
    public sealed class BedInteractable : MonoBehaviour, IInteractable
    {
        public const string DefaultPrompt = "Sleep until 07:00 — save";

        [Tooltip("HUD prompt shown while looking at the bed.")]
        [SerializeField] private string promptText = DefaultPrompt;

        /// <summary>Ticks advanced by the last successful Interact (0 before the first sleep).</summary>
        public int LastTicksSlept { get; private set; }

        /// <summary>Why the last Interact did nothing ("" after a successful sleep).</summary>
        public string LastError { get; private set; } = "";

        public string GetPromptText()
        {
            return string.IsNullOrEmpty(promptText) ? DefaultPrompt : promptText;
        }

        public void Interact()
        {
            GameManager manager = GameManager.Instance;
            if (manager == null || manager.State == null)
            {
                LastError = "no active game";
                return;
            }

            LastError = "";
            // Sleep() advances to the next 07:00 tick by tick (simulating the world and raising
            // the usual GameEvents) and then calls SaveNow().
            LastTicksSlept = manager.Sleep();
        }
    }
}
