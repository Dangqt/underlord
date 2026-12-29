// Game-side stubs (NOT part of the repo): minimal contracts the WorldUI files read.
using Underlord.Core;
using Underlord.Gameplay.Characters;
using Underlord.Gameplay.WorldUI;
using UnityEngine;

namespace Underlord.Gameplay.Characters
{
    // Mirrors the real enum values in Scripts/Gameplay/Characters/CharacterRecipe.cs (stub keeps the harness light).
    public enum CharacterArchetype
    {
        Player = 0,
        Darlene = 1,
        Randy = 2,
        Shopkeeper = 3,
        Customer = 4,
        Cop = 5,
        Botanist = 6
    }

    public sealed class ProceduralCharacter : MonoBehaviour
    {
        public const string HeadAnchorObjectName = "HeadAnchor";
        public string DisplayName { get; set; } = "";
        public bool IsPlayer { get; set; }
        public Transform HeadAnchor { get; set; }
        public CharacterArchetype Archetype { get; set; } = CharacterArchetype.Customer;
    }
}

namespace Underlord.Gameplay
{
    public enum NpcCharacterPreset { Darlene = 0, Randy = 1, Shopkeeper = 2 }

    public sealed class NpcCharacterPresenter : MonoBehaviour
    {
        public NpcCharacterPreset Preset { get; set; }
        public ProceduralCharacter Character { get; set; }

        public static string DisplayNameFor(NpcCharacterPreset which)
        {
            switch (which)
            {
                case NpcCharacterPreset.Randy: return "Randy";
                case NpcCharacterPreset.Shopkeeper: return "Shopkeeper";
                default: return "Darlene";
            }
        }
    }

    public sealed class PlayerInteractor : MonoBehaviour
    {
        public IInteractable CurrentTarget { get; set; }
        public string CurrentPrompt { get; set; } = "";
    }

    public sealed class TestInteractable : MonoBehaviour, IInteractable, IInteractAltHint
    {
        public string PromptText = "";
        public string AltHintLine { get; set; } = "";   // "" = no alt hint (IInteractAltHint)
        public int InteractCount;
        public int PromptTextCalls;
        public string GetPromptText() { PromptTextCalls++; return PromptText; }
        public void Interact() { InteractCount++; }
    }
}
