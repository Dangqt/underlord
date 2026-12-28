using System;
using UnityEngine;

namespace Underlord.Gameplay.Characters
{
    /// <summary>
    /// Static factory for procedurally generated characters (playable body + every NPC).
    ///
    ///   Spawn(recipe, parent, pos, yawDeg)  -> root "Character_&lt;Archetype&gt;_&lt;DisplayName&gt;"
    ///       + ProceduralCharacter (builds body/head meshes, HeadAnchor, nameplate for !IsPlayer)
    ///       + CapsuleCollider (height = recipe.Height, radius 0.28, centre y = height / 2)
    ///   SpawnPlayer / SpawnDarlene / SpawnRandy / SpawnShopkeeper / SpawnBotanist -> fixed presets
    ///   SpawnCustomer(seed) / SpawnCop(seed) -> seeded recipes (CharacterRecipeGenerator)
    ///   SpawnArchetype(archetype, seed)      -> one entry point for spawners
    ///
    /// front = local +Z; yawDeg 0 faces +Z. GameObject is created inactive so Awake does not build
    /// with default inspector values before Init assigns the recipe; it is activated after Init.
    /// </summary>
    public static class CharacterAssembler
    {
        /// <summary>Capsule collider radius at the feet (metres).</summary>
        public const float ColliderRadius = 0.28f;

        /// <summary>Spawns a character root for <paramref name="recipe"/> under <paramref name="parent"/> at pos, facing yawDeg.</summary>
        public static GameObject Spawn(CharacterRecipe recipe, Transform parent, Vector3 pos, float yawDeg)
        {
            if (recipe == null) throw new ArgumentNullException("recipe");

            string displayName = CharacterNames.Resolve(recipe.DisplayName, recipe.Archetype);
            GameObject go = new GameObject("Character_" + recipe.Archetype + "_" + displayName);
            Transform t = go.transform;
            t.SetParent(parent, false);
            t.position = pos;
            t.rotation = Quaternion.Euler(0f, yawDeg, 0f);

            go.SetActive(false);

            ProceduralCharacter character = go.AddComponent<ProceduralCharacter>();
            CapsuleCollider collider = go.AddComponent<CapsuleCollider>();
            float height = recipe.Height;
            collider.height = height;
            collider.radius = ColliderRadius;
            collider.center = new Vector3(0f, height * 0.5f, 0f);

            character.Init(recipe, recipe.Archetype == CharacterArchetype.Player);
            // Character lighting: one URP Lit model for every body part + a soft dusk fill light on every NPC
            // (the player body in first person carries none). See CharacterFillLight.
            if (recipe.Archetype != CharacterArchetype.Player) CharacterFillLight.Attach(go);

            go.SetActive(true);
            return go;
        }

        /// <summary>Playable body ("the suit"): CharacterPresets.Player(), IsPlayer = true, no nameplate.</summary>
        public static GameObject SpawnPlayer(Transform parent, Vector3 pos, float yawDeg = 0f)
        {
            return Spawn(CharacterPresets.Player(), parent, pos, yawDeg);
        }

        /// <summary>
        /// Playable body built from a named model key (e.g. "Char_mac_tulley" for a playable
        /// character from Resources/Characters/). Same player setup as the 3-arg overload
        /// (CharacterPresets.Player(), IsPlayer = true, no nameplate, capsule collider, head anchor,
        /// model scale 1). Falls back to the default "Player" model when <paramref name="modelKey"/>
        /// is null/empty or has no imported model; never throws.
        /// </summary>
        public static GameObject SpawnPlayer(Transform parent, Vector3 pos, float yawDeg, string modelKey)
        {
            CharacterRecipe recipe = CharacterPresets.Player();
            string key = modelKey == null ? "" : modelKey.Trim();
            if (key.Length > 0 && CharacterModelLibrary.Load(key) != null) recipe.ModelKey = key;
            return Spawn(recipe, parent, pos, yawDeg);
        }

        /// <summary>Darlene preset (slim, plaid flannel, trucker cap, crate of 4 bottles) at pos / yawDeg.</summary>
        public static GameObject SpawnDarlene(Transform parent, Vector3 pos, float yawDeg = 0f)
        {
            return Spawn(CharacterPresets.Darlene(), parent, pos, yawDeg);
        }

        /// <summary>Randy preset (burly, grey hair + moustache, blue shirt, canvas apron, arms crossed).</summary>
        public static GameObject SpawnRandy(Transform parent, Vector3 pos, float yawDeg = 0f)
        {
            return Spawn(CharacterPresets.Randy(), parent, pos, yawDeg);
        }

        /// <summary>Shopkeeper preset (khaki shirt, hard hat, canvas apron, tool belt).</summary>
        public static GameObject SpawnShopkeeper(Transform parent, Vector3 pos, float yawDeg = 0f)
        {
            return Spawn(CharacterPresets.Shopkeeper(), parent, pos, yawDeg);
        }

        /// <summary>Rosa the Botanist preset (slim, chambray shirt, olive canvas apron, work pants, boots, bun, 1.66 m; model key "Botanist"). L2-07.</summary>
        public static GameObject SpawnBotanist(Transform parent, Vector3 pos, float yawDeg = 0f)
        {
            return Spawn(CharacterPresets.Botanist(), parent, pos, yawDeg);
        }

        /// <summary>Seeded customer NPC (name, parts, palette and height vary deterministically by seed).</summary>
        public static GameObject SpawnCustomer(int seed, Transform parent, Vector3 pos, float yawDeg = 0f)
        {
            return Spawn(CharacterRecipeGenerator.Customer(seed), parent, pos, yawDeg);
        }

        /// <summary>Seeded night-cop NPC (uniform coat, cop cap, radio/holster, officer name from the pool).</summary>
        public static GameObject SpawnCop(int seed, Transform parent, Vector3 pos, float yawDeg = 0f)
        {
            return Spawn(CharacterRecipeGenerator.Cop(seed), parent, pos, yawDeg);
        }

        /// <summary>Recipe from CharacterRecipeGenerator.ForArchetype(archetype, seed) then Spawn.</summary>
        public static GameObject SpawnArchetype(CharacterArchetype archetype, int seed, Transform parent, Vector3 pos, float yawDeg = 0f)
        {
            return Spawn(CharacterRecipeGenerator.ForArchetype(archetype, seed), parent, pos, yawDeg);
        }
    }
}
