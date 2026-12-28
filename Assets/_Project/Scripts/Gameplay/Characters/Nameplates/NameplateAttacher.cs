using UnityEngine;

namespace Underlord.Gameplay.Characters.Nameplates
{
    /// <summary>
    /// One-call hook that puts a floating name on any character (procedural or prefab) — T-021.
    /// Contract with Theo's ProceduralCharacter (namespace Underlord.Gameplay.Characters):
    ///
    ///     NameplateAttacher.Attach(gameObject, recipe.DisplayName, HeadAnchor, isPlayer: false)
    ///
    /// Never pass isPlayer = true for the player's own body: Attach returns null and creates nothing.
    /// Independent from Theo's classes on purpose (compiles even if ProceduralCharacter changes).
    /// </summary>
    public static class NameplateAttacher
    {
        /// <summary>Name of the child object that carries the <see cref="CharacterNameplate"/> component.</summary>
        public const string NameplateObjectName = "Nameplate";

        /// <summary>
        /// Attach (or return the existing) <see cref="CharacterNameplate"/> for <paramref name="character"/> and bind it.
        /// Returns null when <paramref name="isPlayer"/> is true (the player's own body never gets a nameplate) or
        /// when <paramref name="character"/> is null.
        /// <paramref name="headAnchor"/> may be null: the label then sits settings.heightAboveRootMeters above the root.
        /// <paramref name="displayName"/> empty/whitespace falls back to <paramref name="roleFallback"/> ("Regular",
        /// "Night cop", ...); if both are empty the component is still returned, hidden, and can be filled later with
        /// CharacterNameplate.SetText.
        /// The nameplate object is parented under <paramref name="character"/>; its TextMeshes are built in code
        /// (legacy TextMesh, built-in runtime font, cream #F1ECE0 text + dark #0F1016 drop-shadow copy).
        /// </summary>
        public static CharacterNameplate Attach(GameObject character, string displayName, Transform headAnchor,
            bool isPlayer = false, string roleFallback = null)
        {
            if (isPlayer || character == null) return null;

            Transform root = character.transform;
            CharacterNameplate plate = character.GetComponentInChildren<CharacterNameplate>(true);
            if (plate == null)
            {
                GameObject go = new GameObject(NameplateObjectName);
                go.transform.SetParent(root, false);
                plate = go.AddComponent<CharacterNameplate>();
            }

            plate.SetCharacterRoot(root);
            plate.Bind(NameplateVisibility.ResolveText(displayName, roleFallback), headAnchor);
            return plate;
        }

        /// <summary>
        /// Convenience overload for generated characters: the name comes from <see cref="CharacterRecipe.DisplayName"/>
        /// with <see cref="CharacterNames.Fallback"/>("Regular", "Night cop", "Darlene", ...) as the role-word fallback.
        /// A Player recipe (archetype Player) or isPlayer = true returns null and creates nothing.
        /// (A literal null second argument is ambiguous with the string overload — cast it to string.)
        /// </summary>
        public static CharacterNameplate Attach(GameObject character, CharacterRecipe recipe, Transform headAnchor, bool isPlayer = false)
        {
            if (isPlayer || recipe == null || recipe.Archetype == CharacterArchetype.Player) return null;
            return Attach(character, recipe.DisplayName, headAnchor, false, CharacterNames.Fallback(recipe.Archetype));
        }
    }
}
