using System;
using System.Collections.Generic;
using UnityEngine;

namespace Underlord.Gameplay.Characters
{
    /// <summary>
    /// Runtime lookup + palette painter for the Blender-authored character models that ship in
    /// Assets/_Project/Resources/Characters/ (T-054; source of truth: character-models.json next to
    /// the FBX files). ProceduralCharacter builds a character from the model when it is present and
    /// falls back to the procedural modular-kit mesh (CharacterMeshBuilder) when it is not.
    ///
    /// Keys (8): Player, Darlene, Randy, Shopkeeper, Cop, CustomerA, CustomerB, Botanist (Rosa, L2).
    ///   Recipe -> key (ModelKeyFor): archetype Player/Darlene/Randy/Shopkeeper/Cop/Botanist -> that
    ///   key; Customer -> (recipe.Seed &amp; 1) == 0 ? "CustomerA" : "CustomerB" (deterministic;
    ///   seed 0 -> CustomerA). Same recipe => same key, always.
    ///
    /// Model contract (from docs/art/characters/blender/build_characters.py, export_fbx):
    ///   root object "&lt;Key&gt;" with the Body mesh, child "Head" (head/hair/hats/glasses, its origin is
    ///   the neck pivot so scaling it grows the head from the neck: CustomerEffects "Big Head");
    ///   front = +Z, up = +Y, feet at y = 0, 1 unit = 1 m; authored heights in DefaultHeight(key).
    ///   One renderer per mesh with one material slot per part role. Material names are either
    ///   "M_&lt;Key&gt;_&lt;role&gt;" (imported project materials, e.g. M_CustomerA_topAccent) or the raw FBX
    ///   names "M_&lt;role&gt;" — RoleOf(material) returns the part after the last '_' either way.
    ///
    /// Palette painting (Paint): only the 8 palette roles (skin, hair, top, topAccent, apron, bottom,
    /// shoes, accessory) are painted from recipe.Palette via a MaterialPropertyBlock (_BaseColor,
    /// alpha 1, plus _Color for non-URP shaders) on the shared-material slot index — shared
    /// materials are never mutated and no material instances are created. This is what makes
    /// CustomerA / CustomerB vary (they are palette-driven placeholders in the FBX) and keeps every
    /// recipe's palette honoured. All other roles (eye, mouth, sole, wood, metal, gold, hatMesh,
    /// glasses, lens, lapel, shirt, ...) keep the colour baked into their material by the import
    /// builder. An empty or invalid palette hex leaves that slot at its baked colour.
    ///
    /// Everything here is engine-tolerant: Load never throws (missing/unimported model -> null,
    /// cached, including negative results) and Paint never throws on null materials/renderers.
    ///
    /// UNITY-UNVERIFIED (no Editor on this machine): the actual FBX import result (root/Head
    /// transform values, material asset names produced by CharacterImportBuilder) and whether
    /// MaterialPropertyBlock _BaseColor tints URP Lit as expected.
    /// </summary>
    public static class CharacterModelLibrary
    {
        /// <summary>Resources folder holding the FBX models (relative to any Resources/ folder).</summary>
        public const string ResourcesFolder = "Characters";

        /// <summary>Name of the wrapper child ProceduralCharacter creates under the character root.</summary>
        public const string ModelObjectName = "Model";

        /// <summary>Name of the head child inside every model (neck pivot).</summary>
        public const string HeadObjectName = "Head";

        public const string PlayerKey = "Player";
        public const string DarleneKey = "Darlene";
        public const string RandyKey = "Randy";
        public const string ShopkeeperKey = "Shopkeeper";
        public const string CopKey = "Cop";
        public const string CustomerAKey = "CustomerA";
        public const string CustomerBKey = "CustomerB";
        public const string BotanistKey = "Botanist";

        private const string BaseColorProperty = "_BaseColor";
        private const string LegacyColorProperty = "_Color";

        /// <summary>All imported model keys (order of character-models.json / build_characters.py).</summary>
        public static readonly string[] Keys =
        {
            PlayerKey, DarleneKey, RandyKey, ShopkeeperKey, CopKey, CustomerAKey, CustomerBKey, BotanistKey
        };

        /// <summary>The 8 palette roles painted from CharacterRecipe.Palette (other roles keep their baked colour).</summary>
        public static readonly string[] PaletteRoles =
        {
            "skin", "hair", "top", "topAccent", "apron", "bottom", "shoes", "accessory"
        };

        // Authored model heights in metres (feet at y = 0) == character-models.json "height".
        // ProceduralCharacter scales the model uniformly by recipe.Height / DefaultHeight(key).
        private static readonly Dictionary<string, float> Heights = new Dictionary<string, float>(StringComparer.Ordinal)
        {
            { PlayerKey, 1.80f },
            { DarleneKey, 1.68f },
            { RandyKey, 1.80f },
            { ShopkeeperKey, 1.74f },
            { CopKey, 1.84f },
            { CustomerAKey, 1.76f },
            { CustomerBKey, 1.70f },
            { BotanistKey, 1.66f }
        };

        // Prefab cache, including negative results (null = not present / failed to load).
        private static readonly Dictionary<string, GameObject> Loaded = new Dictionary<string, GameObject>(StringComparer.Ordinal);
        private static readonly HashSet<string> MissingNoted = new HashSet<string>(StringComparer.Ordinal);
        private static readonly HashSet<string> HeadlessNoted = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Number of keys currently in the load cache (present and missing).</summary>
        public static int CachedCount { get { return Loaded.Count; } }

        /// <summary>Drops the prefab / log caches (tests, play-mode exit with domain reload disabled).</summary>
        public static void ResetCache()
        {
            Loaded.Clear();
            MissingNoted.Clear();
            HeadlessNoted.Clear();
        }

        /// <summary>True for the 8 keys that have an imported model.</summary>
        public static bool HasKey(string key)
        {
            return !string.IsNullOrEmpty(key) && Heights.ContainsKey(key);
        }

        /// <summary>Authored height of the model in metres; 0 for unknown keys.</summary>
        public static float DefaultHeight(string key)
        {
            float h;
            return key != null && Heights.TryGetValue(key, out h) ? h : 0f;
        }

        /// <summary>
        /// The model key a recipe is built from. Deterministic: an explicit recipe.ModelKey wins
        /// (e.g. "Char_mac_tulley" for a playable character); otherwise presets map by archetype;
        /// customers alternate CustomerA / CustomerB on the low bit of recipe.Seed (seed 0 ->
        /// CustomerA). Load(key) reads any Resources/Characters/&lt;key&gt; by name, so keys beyond
        /// the 8 base presets need no table entry here (DefaultHeight returns 0 -> scale 1).
        /// </summary>
        public static string ModelKeyFor(CharacterRecipe recipe)
        {
            if (recipe == null) return null;
            if (!string.IsNullOrEmpty(recipe.ModelKey)) return recipe.ModelKey.Trim();
            switch (recipe.Archetype)
            {
                case CharacterArchetype.Player: return PlayerKey;
                case CharacterArchetype.Darlene: return DarleneKey;
                case CharacterArchetype.Randy: return RandyKey;
                case CharacterArchetype.Shopkeeper: return ShopkeeperKey;
                case CharacterArchetype.Cop: return CopKey;
                case CharacterArchetype.Botanist: return BotanistKey;
                default: return (recipe.Seed & 1) == 0 ? CustomerAKey : CustomerBKey;
            }
        }

        /// <summary>
        /// Loads the model prefab for <paramref name="key"/> from Resources/Characters/&lt;key&gt;. Cached,
        /// including misses. Null (never an exception) when the key is unknown or the FBX is not
        /// imported / not under Resources.
        /// </summary>
        public static GameObject Load(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            GameObject cached;
            if (Loaded.TryGetValue(key, out cached)) return cached;

            GameObject prefab = null;
            try
            {
                prefab = Resources.Load<GameObject>(ResourcesFolder + "/" + key);
            }
            catch (Exception)
            {
                prefab = null;
            }
            Loaded[key] = prefab;
            return prefab;
        }

        /// <summary>True the first time a missing model is reported for key (so the log happens once per key).</summary>
        internal static bool NoteMissing(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            return MissingNoted.Add(key);
        }

        /// <summary>True the first time a model without a "Head" child is reported for key.</summary>
        internal static bool NoteHeadless(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            return HeadlessNoted.Add(key);
        }

        /// <summary>
        /// The part role of a character material: the text after the last '_' of its name.
        /// "M_CustomerA_topAccent" -> "topAccent", "M_topAccent" -> "topAccent", "M_skin" -> "skin".
        /// Empty string for null/unnamed materials; the whole name when it has no '_'.
        /// </summary>
        public static string RoleOf(Material material)
        {
            if (material == null) return string.Empty;
            return RoleOf(material.name);
        }

        /// <summary>Role part of a material name: text after the last '_' (see RoleOf(Material)).</summary>
        public static string RoleOf(string materialName)
        {
            if (string.IsNullOrEmpty(materialName)) return string.Empty;
            int cut = materialName.LastIndexOf('_');
            if (cut < 0) return materialName;
            if (cut == materialName.Length - 1) return string.Empty;
            return materialName.Substring(cut + 1);
        }

        /// <summary>True for the 8 roles painted from the recipe palette.</summary>
        public static bool IsPaletteRole(string role)
        {
            if (string.IsNullOrEmpty(role)) return false;
            for (int i = 0; i < PaletteRoles.Length; i++)
            {
                if (string.Equals(PaletteRoles[i], role, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        /// <summary>Palette hex for one of the 8 palette roles; null for any other role or a null palette.</summary>
        public static string PaletteHex(CharacterPalette palette, string role)
        {
            if (palette == null || string.IsNullOrEmpty(role)) return null;
            switch (role)
            {
                case "skin": return palette.skin;
                case "hair": return palette.hair;
                case "top": return palette.top;
                case "topAccent": return palette.topAccent;
                case "apron": return palette.apron;
                case "bottom": return palette.bottom;
                case "shoes": return palette.shoes;
                case "accessory": return palette.accessory;
                default: return null;
            }
        }

        /// <summary>
        /// Renderers of a model instance in deterministic order: renderers on the model root
        /// (the Body) first, then the rest in hierarchy order (the Head, ...).
        /// </summary>
        public static Renderer[] CollectRenderers(GameObject modelRoot)
        {
            if (modelRoot == null) return new Renderer[0];
            Renderer[] all = modelRoot.GetComponentsInChildren<Renderer>(true);
            if (all == null || all.Length == 0) return new Renderer[0];

            int rootCount = 0;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].gameObject == modelRoot) rootCount++;
            }
            if (rootCount == 0 || rootCount == all.Length) return all;

            Renderer[] ordered = new Renderer[all.Length];
            int w = 0;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].gameObject == modelRoot) ordered[w++] = all[i];
            }
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null || all[i].gameObject != modelRoot) ordered[w++] = all[i];
            }
            return ordered;
        }

        /// <summary>Depth-first search for a descendant transform with the given GameObject name (null when absent).</summary>
        public static Transform FindDescendant(Transform root, string objectName)
        {
            if (root == null || string.IsNullOrEmpty(objectName)) return null;
            int count = root.childCount;
            for (int i = 0; i < count; i++)
            {
                Transform child = root.GetChild(i);
                if (child == null) continue;
                if (string.Equals(child.gameObject.name, objectName, StringComparison.Ordinal)) return child;
                Transform nested = FindDescendant(child, objectName);
                if (nested != null) return nested;
            }
            return null;
        }

        /// <summary>Paints every renderer of a character from the recipe palette (see Paint(Renderer, CharacterPalette)).</summary>
        public static void Paint(Renderer[] renderers, CharacterPalette palette)
        {
            if (renderers == null || palette == null) return;
            for (int i = 0; i < renderers.Length; i++) Paint(renderers[i], palette);
        }

        /// <summary>
        /// Paints one renderer's palette-role material slots from <paramref name="palette"/> using a
        /// MaterialPropertyBlock per slot (_BaseColor = hex colour with alpha 1, plus _Color for
        /// non-URP shaders). Slots whose role is not one of the 8 palette roles, are null, or have an
        /// empty / invalid palette hex are left untouched. Returns the number of slots painted.
        /// </summary>
        public static int Paint(Renderer renderer, CharacterPalette palette)
        {
            if (renderer == null || palette == null) return 0;
            Material[] shared = renderer.sharedMaterials;
            if (shared == null || shared.Length == 0) return 0;

            int painted = 0;
            for (int slot = 0; slot < shared.Length; slot++)
            {
                string role = RoleOf(shared[slot]);
                if (!IsPaletteRole(role)) continue;
                string hex = PaletteHex(palette, role);
                if (string.IsNullOrEmpty(hex) || !CharacterPalette.IsHex(hex)) continue;

                Color color = CharacterPalette.ToColor(hex);
                color.a = 1f;
                MaterialPropertyBlock block = new MaterialPropertyBlock();
                block.SetColor(BaseColorProperty, color);
                block.SetColor(LegacyColorProperty, color);
                renderer.SetPropertyBlock(block, slot);
                painted++;
            }
            return painted;
        }
    }
}
