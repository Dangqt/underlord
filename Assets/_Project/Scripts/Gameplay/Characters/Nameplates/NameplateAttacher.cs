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
    ///
    /// Role accent (AAA Wave 3, docs/narrative/nameplate-spec.md §13): every Attach resolves a
    /// <see cref="NameplateRole"/> for the thin accent bar — explicit <see cref="RoleForArchetype"/> /
    /// caller-supplied role first, else keyword classification of the role word / display name
    /// (<see cref="NameplateStyle.RoleFromText"/>). Unknown → <see cref="NameplateRole.Default"/> (no bar).
    /// </summary>
    public static class NameplateAttacher
    {
        /// <summary>Name of the child object that carries the <see cref="CharacterNameplate"/> component.</summary>
        public const string NameplateObjectName = "Nameplate";

        /// <summary>Role family for a generated character archetype (Theo's CharacterArchetype). Player → Default (never attached).</summary>
        public static NameplateRole RoleForArchetype(CharacterArchetype archetype)
        {
            switch (archetype)
            {
                case CharacterArchetype.Shopkeeper: return NameplateRole.Shopkeeper;
                case CharacterArchetype.Cop: return NameplateRole.Law;
                case CharacterArchetype.Customer: return NameplateRole.Civilian;
                case CharacterArchetype.Botanist: return NameplateRole.Worker;
                case CharacterArchetype.Darlene: return NameplateRole.Ally;
                case CharacterArchetype.Randy: return NameplateRole.Ally;
                default: return NameplateRole.Default;
            }
        }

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
        /// Role accent: a ProceduralCharacter on <paramref name="character"/> gives its Archetype role; otherwise the
        /// role word / display name is classified by keyword; unknown → Default (neutral parchment, no bar).
        /// </summary>
        public static CharacterNameplate Attach(GameObject character, string displayName, Transform headAnchor,
            bool isPlayer = false, string roleFallback = null)
        {
            if (isPlayer || character == null) return null;
            NameplateRole role = NameplateRole.Default;
            ProceduralCharacter pc = character.GetComponent<ProceduralCharacter>();
            if (pc != null) role = RoleForArchetype(pc.Archetype);
            if (role == NameplateRole.Default) role = NameplateStyle.RoleFromText(roleFallback);
            if (role == NameplateRole.Default) role = NameplateStyle.RoleFromText(displayName);
            return Attach(character, displayName, headAnchor, false, roleFallback, role);
        }

        /// <summary>
        /// Additive overload (AAA Wave 3): same as the 5-argument Attach with an explicit role family for the
        /// thin accent bar under the name. Pass <see cref="NameplateRole.Default"/> for the neutral look (no bar).
        /// </summary>
        public static CharacterNameplate Attach(GameObject character, string displayName, Transform headAnchor,
            bool isPlayer, string roleFallback, NameplateRole role)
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
            plate.SetRole(role);
            plate.Bind(NameplateVisibility.ResolveText(displayName, roleFallback), headAnchor);
            return plate;
        }

        /// <summary>
        /// Convenience overload for generated characters: the name comes from <see cref="CharacterRecipe.DisplayName"/>
        /// with <see cref="CharacterNames.Fallback"/>("Regular", "Night cop", "Darlene", ...) as the role-word fallback.
        /// A Player recipe (archetype Player) or isPlayer = true returns null and creates nothing.
        /// (A literal null second argument is ambiguous with the string overload — cast it to string.)
        /// Role accent comes from <see cref="RoleForArchetype"/>.
        /// </summary>
        public static CharacterNameplate Attach(GameObject character, CharacterRecipe recipe, Transform headAnchor, bool isPlayer = false)
        {
            if (isPlayer || recipe == null || recipe.Archetype == CharacterArchetype.Player) return null;
            return Attach(character, recipe.DisplayName, headAnchor, false, CharacterNames.Fallback(recipe.Archetype),
                RoleForArchetype(recipe.Archetype));
        }
    }
}
