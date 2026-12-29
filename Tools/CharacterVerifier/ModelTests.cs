// T-054: CharacterModelLibrary (key mapping, role parsing, MaterialPropertyBlock palette painting,
// Resources cache) + ProceduralCharacter model path (Blender FBX under "Model", Head child, uniform
// scale to recipe.Height, fallback + log-once). Runs against the hand-written stubs in
// UnityStubs.cs where Resources is a registry of fake prefabs — the real FBX import is Unity-verified.
using System;
using UnityEngine;
using Underlord.Gameplay.Characters;
using Underlord.Gameplay.Characters.Nameplates;

namespace Underlord.CharacterVerifier
{
    public class ModelTests
    {
        private const string ResourcePath = "Characters/";

        // ---------------------------------------------------------------------------------------------
        //  helpers
        // ---------------------------------------------------------------------------------------------

        private static void Reset()
        {
            Resources.Clear();
            CharacterModelLibrary.ResetCache();
            CharacterMaterials.ClearCache();
            NameplateAttacher.Calls.Clear();
            Debug.Logs.Clear();
            Debug.Warnings.Clear();
        }

        private static Material Mat(string name)
        {
            Material m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.name = name;
            return m;
        }

        private static Material[] Mats(params string[] names)
        {
            Material[] arr = new Material[names.Length];
            for (int i = 0; i < names.Length; i++) arr[i] = Mat(names[i]);
            return arr;
        }

        /// <summary>
        /// Fake imported FBX: root "&lt;key&gt;" with a Body MeshRenderer, child "Head" (neck pivot) with its own
        /// renderer and — when <paramref name="limbs"/> is set — the T-077 split limb children LegL/LegR
        /// (origin at the hip pivot) and, unless <paramref name="arms"/> is false, ArmL/ArmR (shoulder pivot).
        /// </summary>
        private static GameObject MakeModel(string key, float headScale = 1f, bool withHead = true, string materialPrefix = null, bool limbs = false, bool arms = true)
        {
            string prefix = materialPrefix ?? ("M_" + key + "_");
            GameObject root = new GameObject(key);
            MeshRenderer body = root.AddComponent<MeshRenderer>();
            body.sharedMaterials = Mats(prefix + "skin", prefix + "top", prefix + "topAccent", prefix + "eye");
            if (withHead)
            {
                GameObject head = new GameObject("Head");
                head.transform.SetParent(root.transform, false);
                head.transform.localPosition = new Vector3(0f, 1.50f, 0f);
                head.transform.localScale = new Vector3(headScale, headScale, headScale);
                MeshRenderer headRenderer = head.AddComponent<MeshRenderer>();
                headRenderer.sharedMaterials = Mats(prefix + "skin", prefix + "hair", prefix + "mouth");
            }
            if (limbs)
            {
                AddLimb(root, "LegL", new Vector3(-0.088f, 0.955f, 0.006f), prefix + "bottom");
                AddLimb(root, "LegR", new Vector3(0.088f, 0.955f, 0.006f), prefix + "bottom");
                if (arms)
                {
                    AddLimb(root, "ArmL", new Vector3(-0.154f, 1.422f, 0f), prefix + "top");
                    AddLimb(root, "ArmR", new Vector3(0.154f, 1.422f, 0f), prefix + "top");
                }
            }
            return root;
        }

        private static GameObject AddLimb(GameObject root, string name, Vector3 pivot, string materialName)
        {
            GameObject limb = new GameObject(name);
            limb.transform.SetParent(root.transform, false);
            limb.transform.localPosition = pivot;
            MeshRenderer renderer = limb.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = Mats(materialName);
            return limb;
        }

        private static void Register(string key, GameObject model)
        {
            Resources.Register(ResourcePath + key, model);
        }

        private static void Near(Vector3 v, float x, float y, float z, string what)
        {
            Check.InRange(v.x, x - 1e-4f, x + 1e-4f, what + " x");
            Check.InRange(v.y, y - 1e-4f, y + 1e-4f, what + " y");
            Check.InRange(v.z, z - 1e-4f, z + 1e-4f, what + " z");
        }

        private static void NearColor(Color actual, string hex, string what)
        {
            Color expected = CharacterPalette.ToColor(hex);
            Check.InRange(actual.r, expected.r - 1e-4f, expected.r + 1e-4f, what + " r (" + hex + ")");
            Check.InRange(actual.g, expected.g - 1e-4f, expected.g + 1e-4f, what + " g (" + hex + ")");
            Check.InRange(actual.b, expected.b - 1e-4f, expected.b + 1e-4f, what + " b (" + hex + ")");
            Check.Equal(1f, actual.a, what + " alpha");
        }

        private static Color BlockColor(Renderer renderer, int slot, out bool has)
        {
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block, slot);
            Color c = block.GetColor("_BaseColor");
            has = !(c.r == 0f && c.g == 0f && c.b == 0f && c.a == 0f);
            return c;
        }

        private static void ExpectPainted(Renderer renderer, int slot, string hex, string what)
        {
            bool has;
            Color c = BlockColor(renderer, slot, out has);
            Check.True(has, what + ": slot " + slot + " should carry a _BaseColor property block");
            NearColor(c, hex, what + " slot " + slot);
        }

        private static void ExpectUnpainted(Renderer renderer, int slot, string what)
        {
            bool has;
            BlockColor(renderer, slot, out has);
            Check.False(has, what + ": slot " + slot + " must keep its baked colour (no property block)");
        }

        // ---------------------------------------------------------------------------------------------
        //  CharacterModelLibrary — pure logic
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void ModelLibrary_KeysHeightsAndManifest()
        {
            Reset();
            string[] keys = CharacterModelLibrary.Keys;
            Check.Equal(8, keys.Length, "8 model keys");
            string[] expectedKeys = { "Player", "Darlene", "Randy", "Shopkeeper", "Cop", "CustomerA", "CustomerB", "Botanist" };
            for (int i = 0; i < expectedKeys.Length; i++) Check.Equal(expectedKeys[i], keys[i], "key " + i);
            Check.Equal("Botanist", CharacterModelLibrary.BotanistKey, "BotanistKey const");

            float[] heights = { 1.80f, 1.68f, 1.80f, 1.74f, 1.84f, 1.76f, 1.70f, 1.66f };
            for (int i = 0; i < keys.Length; i++)
            {
                Check.True(CharacterModelLibrary.HasKey(keys[i]), "HasKey " + keys[i]);
                Check.InRange(CharacterModelLibrary.DefaultHeight(keys[i]), heights[i] - 1e-4f, heights[i] + 1e-4f, "DefaultHeight " + keys[i]);
            }
            Check.Equal(0f, CharacterModelLibrary.DefaultHeight("Nope"), "unknown key height 0");
            Check.False(CharacterModelLibrary.HasKey("CustomerDefault"), "CustomerDefault is not a model key");
            Check.False(CharacterModelLibrary.HasKey(null), "null key");
            Check.Equal(0f, CharacterModelLibrary.DefaultHeight(null), "null key height");

            if (Models.Loaded)
            {
                string[] manifestKeys = Models.BaseKeys; // the 8 NPC / preset models (Char_* playable + bond models are separate)
                Check.Equal(manifestKeys.Length, keys.Length, "manifest base key count == library Keys");
                for (int i = 0; i < manifestKeys.Length; i++)
                {
                    bool known = false;
                    for (int k = 0; k < keys.Length; k++) if (keys[k] == manifestKeys[i]) known = true;
                    Check.True(known, "manifest key '" + manifestKeys[i] + "' is in CharacterModelLibrary.Keys");
                }
                for (int i = 0; i < keys.Length; i++)
                {
                    string key = keys[i];
                    Check.True(Models.Has(key), "manifest has " + key);
                    float mh = Models.Height(key);
                    Check.InRange(CharacterModelLibrary.DefaultHeight(key), mh - 1e-4f, mh + 1e-4f, "DefaultHeight == manifest height for " + key);
                    Check.InRange(Models.Tris(key), 500, 5000, "manifest tris budget (<= 5000) for " + key);
                }
                Console.WriteLine("  models: " + string.Join(", ", keys));
            }
        }

        [Test]
        private void ModelLibrary_PresetPalettes_MatchBakedModelPalettes()
        {
            Reset();
            if (!Models.Loaded)
            {
                Console.WriteLine("  [models] manifest missing - preset-palette vs baked-model check skipped");
                return;
            }
            CharacterRecipe[] presets = { CharacterPresets.Player(), CharacterPresets.Darlene(), CharacterPresets.Randy(), CharacterPresets.Shopkeeper(), CharacterPresets.Cop(), CharacterPresets.Botanist() };
            for (int p = 0; p < presets.Length; p++)
            {
                CharacterRecipe recipe = presets[p];
                string key = CharacterModelLibrary.ModelKeyFor(recipe);
                for (int r = 0; r < CharacterModelLibrary.PaletteRoles.Length; r++)
                {
                    string role = CharacterModelLibrary.PaletteRoles[r];
                    string baked = Models.PaletteHex(key, role);
                    Check.NotNull(baked, "manifest palette " + key + "." + role);
                    string recipeHex = CharacterModelLibrary.PaletteHex(recipe.Palette, role);
                    Check.True(string.Equals(baked, recipeHex, StringComparison.OrdinalIgnoreCase),
                        "preset " + key + " palette role " + role + " == baked model palette (model " + baked + ", recipe " + recipeHex + ")");
                }
            }
        }

        [Test]
        private void ModelLibrary_ModelKeyFor_MapsArchetypesAndCustomerSeedParity()
        {
            Reset();
            Check.Equal("Player", CharacterModelLibrary.ModelKeyFor(CharacterPresets.Player()), "Player preset");
            Check.Equal("Darlene", CharacterModelLibrary.ModelKeyFor(CharacterPresets.Darlene()), "Darlene preset");
            Check.Equal("Randy", CharacterModelLibrary.ModelKeyFor(CharacterPresets.Randy()), "Randy preset");
            Check.Equal("Shopkeeper", CharacterModelLibrary.ModelKeyFor(CharacterPresets.Shopkeeper()), "Shopkeeper preset");
            Check.Equal("CustomerA", CharacterModelLibrary.ModelKeyFor(CharacterPresets.CustomerDefault()), "CustomerDefault (seed 0) -> CustomerA");
            Check.Equal("Cop", CharacterModelLibrary.ModelKeyFor(CharacterPresets.Cop()), "Cop preset");
            Check.Equal("Cop", CharacterModelLibrary.ModelKeyFor(CharacterRecipeGenerator.Cop(7)), "Cop seed 7");
            Check.Equal("Botanist", CharacterModelLibrary.ModelKeyFor(CharacterPresets.Botanist()), "Botanist preset");
            CharacterRecipe oddSeedRosa = CharacterPresets.Botanist();
            oddSeedRosa.Seed = 7;
            Check.Equal("Botanist", CharacterModelLibrary.ModelKeyFor(oddSeedRosa), "Botanist key ignores seed parity (only Customer uses it)");

            string[] all = { "Player", "Darlene", "Randy", "Shopkeeper", "Cop", "Botanist" };
            CharacterArchetype[] arch = { CharacterArchetype.Player, CharacterArchetype.Darlene, CharacterArchetype.Randy, CharacterArchetype.Shopkeeper, CharacterArchetype.Cop, CharacterArchetype.Botanist };
            for (int i = 0; i < arch.Length; i++)
            {
                for (int seed = -3; seed <= 4; seed++)
                {
                    CharacterRecipe r = CharacterRecipeGenerator.ForArchetype(arch[i], seed);
                    Check.Equal(all[i], CharacterModelLibrary.ModelKeyFor(r), "archetype " + arch[i] + " seed " + seed + " ignores seed");
                }
            }

            for (int seed = -4; seed <= 9; seed++)
            {
                CharacterRecipe r = CharacterRecipeGenerator.Customer(seed);
                string expected = (seed & 1) == 0 ? "CustomerA" : "CustomerB";
                Check.Equal(expected, CharacterModelLibrary.ModelKeyFor(r), "customer seed " + seed);
            }
            // deterministic: same recipe -> same key every time
            CharacterRecipe c = CharacterRecipeGenerator.Customer(41);
            Check.Equal(CharacterModelLibrary.ModelKeyFor(c), CharacterModelLibrary.ModelKeyFor(c), "key deterministic");
            Check.Equal("CustomerB", CharacterModelLibrary.ModelKeyFor(c), "seed 41 odd -> CustomerB");
            Check.Equal(null, CharacterModelLibrary.ModelKeyFor(null), "null recipe -> null key");
            // only the two customer models are ever produced for customers
            for (int seed = 0; seed < 200; seed++)
            {
                string k = CharacterModelLibrary.ModelKeyFor(CharacterRecipeGenerator.Customer(seed));
                Check.True(k == "CustomerA" || k == "CustomerB", "customer key is CustomerA/B, got " + k);
            }
        }

        [Test]
        private void Botanist_Rosa_RecipePresetNames_AndBakedModelPalette()
        {
            Reset();
            // enum values: the six original archetypes keep their numbers, Botanist is appended at 6
            Check.Equal(0, (int)CharacterArchetype.Player, "archetype Player = 0");
            Check.Equal(1, (int)CharacterArchetype.Darlene, "archetype Darlene = 1");
            Check.Equal(2, (int)CharacterArchetype.Randy, "archetype Randy = 2");
            Check.Equal(3, (int)CharacterArchetype.Shopkeeper, "archetype Shopkeeper = 3");
            Check.Equal(4, (int)CharacterArchetype.Customer, "archetype Customer = 4");
            Check.Equal(5, (int)CharacterArchetype.Cop, "archetype Cop = 5");
            Check.Equal(6, (int)CharacterArchetype.Botanist, "archetype Botanist = 6");

            CharacterRecipe rosa = CharacterPresets.Botanist();
            Check.Equal(CharacterArchetype.Botanist, rosa.Archetype, "Botanist archetype");
            Check.Equal(0, rosa.Seed, "Botanist preset seed 0");
            Check.Equal("Rosa", rosa.DisplayName, "Botanist display name");
            Check.Equal(0, rosa.Validate().Count, "Botanist recipe validates");
            Check.Equal(0, CharacterPresets.ValidateAll().Count, "ValidateAll (incl. Botanist) is clean");
            Check.Equal(CharacterPartIds.BuildSlim, rosa.Build, "Botanist build slim");
            Check.Equal(CharacterPartIds.HeadRound, rosa.Head, "Botanist head round");
            Check.Equal(CharacterPartIds.HairBun, rosa.Hair, "Botanist hair bun");
            Check.Equal(CharacterPartIds.FacialHairNone, rosa.FacialHair, "Botanist facial hair none");
            Check.Equal(CharacterPartIds.HatNone, rosa.Hat, "Botanist hat none (straw hat is model-only)");
            Check.Equal(CharacterPartIds.TopShirt, rosa.Top, "Botanist top shirt");
            Check.Equal(CharacterPartIds.ApronCanvas, rosa.Apron, "Botanist apron canvas_apron");
            Check.Equal(CharacterPartIds.BottomWorkPants, rosa.Bottom, "Botanist bottom work_pants");
            Check.Equal(CharacterPartIds.ShoesWorkBoots, rosa.Shoes, "Botanist shoes work_boots");
            Check.Equal(CharacterPartIds.AccessoryNone, rosa.Accessory, "Botanist accessory none");
            Check.Equal(1.66f, CharacterPresets.BotanistHeight, "BotanistHeight 1.66");
            Check.InRange(rosa.Height, 1.659f, 1.661f, "Botanist recipe height 1.66 m");
            CharacterRecipe rosa2 = CharacterPresets.Botanist();
            Check.True(ReferenceEquals(rosa, rosa2) == false, "Botanist() returns a fresh instance");
            Check.True(rosa.SameAs(rosa2), "Botanist() content-equal instances");

            // palette: the 8 recipe roles (docs/design/level2-botanicals.md §1 table)
            CharacterPalette p = rosa.Palette;
            Check.Equal("#B98562", p.skin, "Botanist skin");
            Check.Equal("#9A8074", p.hair, "Botanist hair");
            Check.Equal("#5E7A8C", p.top, "Botanist top");
            Check.Equal("#C99A3E", p.topAccent, "Botanist topAccent");
            Check.Equal("#6B6A4A", p.apron, "Botanist apron");
            Check.Equal("#4A4338", p.bottom, "Botanist bottom");
            Check.Equal("#5A4532", p.shoes, "Botanist shoes");
            Check.Equal("#B08A55", p.accessory, "Botanist accessory");
            Check.True(p.IsValid(), "Botanist palette valid");
            Check.Equal("#B98562", CharacterPresets.BotanistSkin, "BotanistSkin const");
            Check.Equal("#C99A3E", CharacterPresets.BotanistBandana, "BotanistBandana const");

            // names
            Check.Equal("Rosa", CharacterNames.BotanistName, "BotanistName");
            Check.Equal("Rosa", CharacterNames.Fallback(CharacterArchetype.Botanist), "Fallback(Botanist)");
            Check.Equal("Rosa", CharacterNames.Resolve(null, CharacterArchetype.Botanist), "null name -> Rosa");
            Check.Equal("Rosa", CharacterNames.Resolve("", CharacterArchetype.Botanist), "empty name -> Rosa");
            Check.Equal("Rosa", CharacterNames.Resolve("   ", CharacterArchetype.Botanist), "blank name -> Rosa");
            Check.Equal("Rosa", CharacterNames.Resolve("  Rosa  ", CharacterArchetype.Botanist), "trims to Rosa");
            Check.Equal("Someone", CharacterNames.Resolve(" Someone ", CharacterArchetype.Botanist), "explicit name wins");

            // generator: ForArchetype(Botanist, seed) -> the fixed Rosa preset (seed ignored), Customer/Cop unchanged
            for (int seed = -3; seed <= 5; seed++)
            {
                CharacterRecipe g = CharacterRecipeGenerator.ForArchetype(CharacterArchetype.Botanist, seed);
                Check.True(g.SameAs(rosa), "ForArchetype(Botanist, " + seed + ") == Botanist preset");
                Check.Equal("Rosa", g.DisplayName, "Botanist name stays Rosa for seed " + seed);
                Check.Equal("Botanist", CharacterModelLibrary.ModelKeyFor(g), "Botanist model key");
            }
            Check.Equal(CharacterArchetype.Customer, CharacterRecipeGenerator.Customer(4).Archetype, "Customer still Customer");
            Check.Equal(CharacterArchetype.Cop, CharacterRecipeGenerator.ForArchetype(CharacterArchetype.Cop, 4).Archetype, "Cop still Cop");

            // manifest: 8 models, Botanist height 1.66, 4 limbs, 18 palette roles, all 8 recipe roles equal the baked palette
            Check.InRange(CharacterModelLibrary.DefaultHeight("Botanist"), 1.66f, 1.66f, "DefaultHeight(Botanist) == 1.66");
            if (Models.Loaded)
            {
                Check.Equal(8, Models.BaseKeys.Length, "manifest lists 8 NPC / preset models (plus 36 Char_* playable + bond models)");
                Check.True(Models.Has("Botanist"), "manifest has Botanist");
                Check.InRange(Models.Height("Botanist"), 1.659f, 1.661f, "manifest Botanist height 1.66");
                Check.InRange(Models.Tris("Botanist"), 500, 5000, "manifest Botanist tris within the 5,000 cap (" + Models.Tris("Botanist") + ")");
                string[] parts = Models.PartNames("Botanist");
                Check.Equal(4, parts.Length, "manifest Botanist parts count (4 limbs)");
                Check.Equal("LegL", parts[0], "manifest part 0 LegL");
                Check.Equal("LegR", parts[1], "manifest part 1 LegR");
                Check.Equal("ArmL", parts[2], "manifest part 2 ArmL");
                Check.Equal("ArmR", parts[3], "manifest part 3 ArmR");
                Check.Equal(19, Models.PaletteCount("Botanist"), "manifest Botanist palette has 19 roles (18 + woodDark for the boot lace panels)");
                for (int r = 0; r < CharacterModelLibrary.PaletteRoles.Length; r++)
                {
                    string role = CharacterModelLibrary.PaletteRoles[r];
                    string baked = Models.PaletteHex("Botanist", role);
                    Check.NotNull(baked, "manifest Botanist palette has role " + role);
                    string recipeHex = CharacterModelLibrary.PaletteHex(p, role);
                    Check.True(string.Equals(baked, recipeHex, StringComparison.OrdinalIgnoreCase),
                        "Botanist recipe role " + role + " (" + recipeHex + ") == baked manifest palette (" + baked + ")");
                }
                Console.WriteLine("  botanist: h=" + Models.Height("Botanist").ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                    + " tris=" + Models.Tris("Botanist") + " parts=" + string.Join(",", parts) + " paletteRoles=" + Models.PaletteCount("Botanist"));
            }
        }

        [Test]
        private void ModelLibrary_RoleOf_ParsesImportedAndRawMaterialNames()
        {
            Check.Equal("top", CharacterModelLibrary.RoleOf(Mat("M_Darlene_top")), "M_Darlene_top");
            Check.Equal("topAccent", CharacterModelLibrary.RoleOf(Mat("M_CustomerA_topAccent")), "M_CustomerA_topAccent");
            Check.Equal("topAccent", CharacterModelLibrary.RoleOf(Mat("M_topAccent")), "raw FBX M_topAccent");
            Check.Equal("skin", CharacterModelLibrary.RoleOf(Mat("M_skin")), "raw FBX M_skin");
            Check.Equal("shoes", CharacterModelLibrary.RoleOf(Mat("M_Player_shoes")), "M_Player_shoes");
            Check.Equal("#A8322A", CharacterModelLibrary.RoleOf(Mat("Char_#A8322A")), "procedural material name is not a palette role");
            Check.Equal("noUnderscore", CharacterModelLibrary.RoleOf(Mat("noUnderscore")), "no underscore -> whole name");
            Check.Equal(string.Empty, CharacterModelLibrary.RoleOf(Mat("trailing_")), "trailing underscore -> empty role");
            Check.Equal(string.Empty, CharacterModelLibrary.RoleOf(Mat("")), "empty name -> empty role");
            Check.Equal(string.Empty, CharacterModelLibrary.RoleOf((Material)null), "null material -> empty role");

            string[] roles = CharacterModelLibrary.PaletteRoles;
            Check.Equal(8, roles.Length, "8 palette roles");
            string[] expected = { "skin", "hair", "top", "topAccent", "apron", "bottom", "shoes", "accessory" };
            for (int i = 0; i < expected.Length; i++)
            {
                Check.Equal(expected[i], roles[i], "palette role " + i);
                Check.True(CharacterModelLibrary.IsPaletteRole(expected[i]), "IsPaletteRole " + expected[i]);
            }
            Check.False(CharacterModelLibrary.IsPaletteRole("eye"), "eye is not a palette role");
            Check.False(CharacterModelLibrary.IsPaletteRole("sole"), "sole is not a palette role");
            Check.False(CharacterModelLibrary.IsPaletteRole("metal"), "metal is not a palette role");
            Check.False(CharacterModelLibrary.IsPaletteRole(null), "null role");
            Check.False(CharacterModelLibrary.IsPaletteRole(""), "empty role");
        }

        [Test]
        private void ModelLibrary_Paint_SetsBaseColorOnPaletteRolesOnly_NoMaterialMutation()
        {
            Reset();
            Material[] shared = Mats("M_CustomerA_skin", "M_CustomerA_top", "M_CustomerA_topAccent", "M_CustomerA_eye", "M_CustomerA_sole", "M_CustomerA_accessory", "M_CustomerA_hatMesh");
            Renderer renderer = new GameObject("paint-test").AddComponent<MeshRenderer>();
            renderer.sharedMaterials = shared;

            CharacterPalette palette = new CharacterPalette("#112233", "#445566", "#778899", "#AABBCC", "#DDEEFF", "#123456", "#654321", "#ABCDEF");
            int painted = CharacterModelLibrary.Paint(renderer, palette);
            Check.Equal(4, painted, "4 of the 7 slots are palette roles (skin, top, topAccent, accessory)");
            ExpectPainted(renderer, 0, "#112233", "skin");
            ExpectPainted(renderer, 1, "#778899", "top");
            ExpectPainted(renderer, 2, "#AABBCC", "topAccent");
            ExpectPainted(renderer, 5, "#ABCDEF", "accessory");
            ExpectUnpainted(renderer, 3, "eye keeps baked colour");
            ExpectUnpainted(renderer, 4, "sole keeps baked colour");
            ExpectUnpainted(renderer, 6, "hatMesh keeps baked colour");

            // the shared materials themselves were not touched: still the same objects, still white (stub default)
            for (int i = 0; i < shared.Length; i++)
            {
                Check.True(ReferenceEquals(shared[i], renderer.sharedMaterials[i]), "sharedMaterials[" + i + "] not replaced");
                Check.InRange(shared[i].color.r, 0.999f, 1.001f, "shared material " + i + " colour untouched");
            }

            // Paint is idempotent and null-safe
            Check.Equal(4, CharacterModelLibrary.Paint(renderer, palette), "second paint paints the same 4 slots");
            ExpectPainted(renderer, 1, "#778899", "top after re-paint");
            Check.Equal(0, CharacterModelLibrary.Paint((Renderer)null, palette), "null renderer");
            Check.Equal(0, CharacterModelLibrary.Paint(renderer, null), "null palette");
            CharacterModelLibrary.Paint((Renderer[])null, palette);
            // renderer with null material slots is tolerated
            Renderer empty = new GameObject("null-mats").AddComponent<MeshRenderer>();
            empty.sharedMaterials = new Material[] { null, Mat("M_Darlene_top") };
            Check.Equal(1, CharacterModelLibrary.Paint(empty, CharacterPresets.DarlenePalette()), "null slot skipped, top painted");
            ExpectUnpainted(empty, 0, "null material slot");
            ExpectPainted(empty, 1, "#A8322A", "Darlene top");
        }

        [Test]
        private void ModelLibrary_Paint_EmptyOrInvalidHexLeavesBakedColour()
        {
            Reset();
            Renderer renderer = new GameObject("paint-invalid").AddComponent<MeshRenderer>();
            renderer.sharedMaterials = Mats("M_Randy_skin", "M_Randy_hair", "M_Randy_top", "M_Randy_shoes");
            CharacterPalette palette = new CharacterPalette("#C98F6B", "", "not-a-colour", "#3A2A1E", "#3A322C", "#2E2C2A", "#3A2A1E", "#C9C7C0");

            int painted = CharacterModelLibrary.Paint(renderer, palette);
            Check.Equal(2, painted, "only valid non-empty palette hexes are painted (skin + shoes)");
            ExpectPainted(renderer, 0, "#C98F6B", "skin");
            ExpectUnpainted(renderer, 1, "empty hair hex leaves the baked colour");
            ExpectUnpainted(renderer, 2, "invalid top hex leaves the baked colour");
            ExpectPainted(renderer, 3, "#3A2A1E", "shoes");
        }

        [Test]
        private void ModelLibrary_Load_CachesPresentAndMissingKeys_NeverThrows()
        {
            Reset();
            Check.Equal(null, CharacterModelLibrary.Load("Darlene"), "no model registered -> null");
            Check.Equal(1, CharacterModelLibrary.CachedCount, "miss is cached");

            // registering after a cached miss stays null until the cache is reset (negative cache)
            Register("Darlene", MakeModel("Darlene"));
            Check.Equal(null, CharacterModelLibrary.Load("Darlene"), "cached miss stays null");
            CharacterModelLibrary.ResetCache();
            GameObject loaded = CharacterModelLibrary.Load("Darlene");
            Check.NotNull(loaded, "loaded after reset");
            Check.True(ReferenceEquals(loaded, CharacterModelLibrary.Load("Darlene")), "prefab instance is cached");
            Check.Equal("Darlene", loaded.name, "prefab name");
            Check.Equal(null, CharacterModelLibrary.Load(null), "null key");
            Check.Equal(null, CharacterModelLibrary.Load(""), "empty key");
            Check.Equal(null, CharacterModelLibrary.Load("NoSuchKey"), "unknown key -> null, no throw");
            Check.Equal(null, CharacterModelLibrary.Load("Characters/Darlene"), "Load takes a bare key, not a path");
        }

        // ---------------------------------------------------------------------------------------------
        //  ProceduralCharacter — model path
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void ModelPath_SpawnPlayer_UsesModel_ScaleOne_NoNameplate()
        {
            Reset();
            Register("Player", MakeModel("Player"));
            CharacterRecipe recipe = CharacterPresets.Player();
            GameObject go = CharacterAssembler.SpawnPlayer(null, new Vector3(1f, 0f, 2f), 0f);
            ProceduralCharacter pc = go.GetComponent<ProceduralCharacter>();

            Check.True(pc.UsesModel, "player uses the imported model");
            Check.Equal("Player", pc.ModelKey, "ModelKey Player");
            Check.True(pc.IsPlayer, "IsPlayer");
            Check.Equal(0, NameplateAttacher.Calls.Count, "player gets no nameplate on the model path");

            Transform wrapper = go.transform.Find("Model");
            Check.NotNull(wrapper, "Model child on the character root");
            Check.True(ReferenceEquals(wrapper.parent, go.transform), "Model parented to the character root");
            Near(wrapper.localPosition, 0f, 0f, 0f, "Model localPosition");
            Check.Equal(0f, wrapper.localRotation.eulerX, "Model rotation x");
            Check.Equal(0f, wrapper.localRotation.eulerY, "Model rotation y");
            Check.Equal(0f, wrapper.localRotation.eulerZ, "Model rotation z");
            // recipe.Height (1.80) == model natural height (1.80) -> scale 1
            float expectedScale = recipe.Height / 1.80f;
            Near(wrapper.localScale, expectedScale, expectedScale, expectedScale, "Model uniform scale");

            Transform fbxRoot = wrapper.Find("Player");
            Check.NotNull(fbxRoot, "instantiated FBX root named after the key under Model");
            Check.Equal("Player", fbxRoot.gameObject.name, "clone suffix removed");
            Check.NotNull(fbxRoot.Find("Head"), "Head child under the FBX root");

            Check.Equal(2, pc.Renderers.Length, "body + head renderers");
            Check.Equal("Player", pc.Renderers[0].gameObject.name, "Renderers[0] is the body (FBX root)");
            Check.Equal("Head", pc.Renderers[1].gameObject.name, "Renderers[1] is the head");
            for (int i = 0; i < pc.Renderers.Length; i++)
            {
                Material[] mats = pc.Renderers[i].sharedMaterials;
                Check.True(mats != null && mats.Length > 0, "renderer " + i + " has materials");
                for (int m = 0; m < mats.Length; m++) Check.NotNull(mats[m], "renderer " + i + " material " + m);
            }

            Check.NotNull(pc.HeadTransform, "HeadTransform");
            Check.Equal("Head", pc.HeadTransform.gameObject.name, "HeadTransform name");
            Check.True(ReferenceEquals(pc.HeadTransform, fbxRoot.Find("Head")), "HeadTransform is the model's Head child");
            Check.True(ReferenceEquals(pc.HeadTransform.parent, fbxRoot), "Head parented to the FBX root");
            Near(pc.HeadTransform.localPosition, 0f, 1.50f, 0f, "Head neck pivot preserved");

            Check.NotNull(pc.HeadAnchor, "HeadAnchor");
            Check.True(ReferenceEquals(pc.HeadAnchor.parent, go.transform), "HeadAnchor parented to the character root");
            Near(pc.HeadAnchor.localPosition, 0f, recipe.Height + 0.17f, 0f, "HeadAnchor (0, Height + 0.17, 0)");

            // model path: the character root itself has no procedural mesh components
            Check.Equal(null, go.GetComponent<MeshFilter>(), "no MeshFilter on the root in the model path");
            Check.Equal(null, go.GetComponent<MeshRenderer>(), "no MeshRenderer on the root in the model path");
            Check.Equal(null, go.transform.Find("Head"), "Head is not a direct child of the root in the model path");

            CapsuleCollider col = go.GetComponent<CapsuleCollider>();
            Check.InRange(col.height, recipe.Height - 1e-4f, recipe.Height + 1e-4f, "collider height = recipe.Height");
            Check.InRange(col.center.y, recipe.Height * 0.5f - 1e-4f, recipe.Height * 0.5f + 1e-4f, "collider centre");

            // palette painted on the model renderers (player skin #CFA07F, top #2E323D, eye untouched)
            ExpectPainted(pc.Renderers[0], 0, "#CFA07F", "player body skin");
            ExpectPainted(pc.Renderers[0], 1, "#2E323D", "player body top");
            ExpectUnpainted(pc.Renderers[0], 3, "player body eye keeps baked colour");
            ExpectPainted(pc.Renderers[1], 1, "#2B2420", "player head hair");
            ExpectUnpainted(pc.Renderers[1], 2, "player head mouth keeps baked colour");
        }

        [Test]
        private void ModelPath_Customers_AlternateModels_AndScaleToRecipeHeight()
        {
            Reset();
            Register("CustomerA", MakeModel("CustomerA"));
            Register("CustomerB", MakeModel("CustomerB"));

            int evenSeed = 2, oddSeed = 3;
            CharacterRecipe evenRecipe = CharacterRecipeGenerator.Customer(evenSeed);
            CharacterRecipe oddRecipe = CharacterRecipeGenerator.Customer(oddSeed);
            Check.True(evenRecipe.Height != 1.76f || oddRecipe.Height != 1.70f, "sanity: customer heights vary"); // random heights

            GameObject a = CharacterAssembler.SpawnCustomer(evenSeed, null, Vector3.zero, 0f);
            ProceduralCharacter pcA = a.GetComponent<ProceduralCharacter>();
            Check.Equal("CustomerA", pcA.ModelKey, "even seed -> CustomerA");
            Check.True(pcA.UsesModel, "CustomerA model used");
            float scaleA = evenRecipe.Height / 1.76f;
            Near(a.transform.Find("Model").localScale, scaleA, scaleA, scaleA, "CustomerA wrapper scaled to recipe.Height / 1.76");

            GameObject b = CharacterAssembler.SpawnCustomer(oddSeed, null, Vector3.zero, 0f);
            ProceduralCharacter pcB = b.GetComponent<ProceduralCharacter>();
            Check.Equal("CustomerB", pcB.ModelKey, "odd seed -> CustomerB");
            Check.True(pcB.UsesModel, "CustomerB model used");
            float scaleB = oddRecipe.Height / 1.70f;
            Near(b.transform.Find("Model").localScale, scaleB, scaleB, scaleB, "CustomerB wrapper scaled to recipe.Height / 1.70");

            // customer palette (not the placeholder baked colours) is painted per recipe
            ExpectPainted(pcA.Renderers[0], 0, evenRecipe.Palette.skin, "CustomerA skin from recipe palette");
            ExpectPainted(pcA.Renderers[1], 1, evenRecipe.Palette.hair, "CustomerA hair from recipe palette");
            ExpectPainted(pcB.Renderers[0], 2, oddRecipe.Palette.topAccent, "CustomerB topAccent from recipe palette");
            ExpectUnpainted(pcA.Renderers[1], 2, "CustomerA mouth keeps baked colour");

            // same seed -> same model + same painted colour (deterministic)
            GameObject a2 = CharacterAssembler.SpawnCustomer(evenSeed, null, Vector3.zero, 0f);
            ProceduralCharacter pcA2 = a2.GetComponent<ProceduralCharacter>();
            Check.Equal("CustomerA", pcA2.ModelKey, "same seed same model");
            ExpectPainted(pcA2.Renderers[0], 0, evenRecipe.Palette.skin, "same seed same skin");
            // the two instances share the imported materials (no runtime material clones), but have separate model objects
            Check.True(ReferenceEquals(pcA.Renderers[0].sharedMaterials[0], pcA2.Renderers[0].sharedMaterials[0]), "imported materials are shared between instances");
            Check.False(ReferenceEquals(a.transform.Find("Model"), a2.transform.Find("Model")), "separate Model wrappers");
        }

        [Test]
        private void ModelPath_ReplayBuild_Rebuild_ResetsHeadScale_SwitchesModel_NoSecondNameplate()
        {
            Reset();
            Register("CustomerA", MakeModel("CustomerA"));
            Register("CustomerB", MakeModel("CustomerB"));
            Register("Darlene", MakeModel("Darlene"));

            GameObject go = CharacterAssembler.SpawnCustomer(2, null, Vector3.zero, 0f);
            ProceduralCharacter pc = go.GetComponent<ProceduralCharacter>();
            Check.Equal("CustomerA", pc.ModelKey, "starts on CustomerA");
            Check.Equal(1, NameplateAttacher.Calls.Count, "one nameplate attach");
            CharacterNameplate plate = go.GetComponentInChildren<CharacterNameplate>(true);
            Check.Equal(pc.DisplayName, plate.DisplayText, "nameplate text");

            // Big Head: the effect scales HeadTransform; a rebuild re-instantiates the model at base scale
            Transform firstHead = pc.HeadTransform;
            firstHead.localScale = new Vector3(1.8f, 1.8f, 1.8f);
            Check.Equal(1.8f, pc.HeadTransform.localScale.x, "head scaled for Big Head");

            CharacterRecipe darlene = CharacterPresets.Darlene();
            pc.Rebuild(darlene);
            Check.True(pc.UsesModel, "still on the model path after Rebuild");
            Check.Equal("Darlene", pc.ModelKey, "rebuilt to the Darlene model");
            Near(go.transform.Find("Model").localScale, darlene.Height / 1.68f, darlene.Height / 1.68f, darlene.Height / 1.68f, "Darlene model scale");
            Check.Equal(1, CountModels(go), "exactly one Model child after rebuild");
            Check.False(ReferenceEquals(firstHead, pc.HeadTransform), "HeadTransform is the new model's Head");
            Near(pc.HeadTransform.localScale, 1f, 1f, 1f, "Head base scale reset on rebuild");
            Check.NotNull(pc.HeadTransform.gameObject.GetComponent<Renderer>(), "new Head has its renderer");
            Check.Equal("Darlene", plate.DisplayText, "nameplate text follows the rebuild");
            Check.Equal(1, NameplateAttacher.Calls.Count, "no second nameplate");
            Near(pc.HeadAnchor.localPosition, 0f, 1.68f + 0.17f, 0f, "HeadAnchor moved with the recipe height");
            ExpectPainted(pc.Renderers[0], 1, "#A8322A", "Darlene top painted after rebuild");
            ExpectUnpainted(pc.Renderers[0], 3, "Darlene body eye untouched after rebuild");

            // rebuild to an odd-seed customer -> CustomerB model
            CharacterRecipe odd = CharacterRecipeGenerator.Customer(5);
            pc.Rebuild(odd);
            Check.Equal("CustomerB", pc.ModelKey, "odd customer rebuild -> CustomerB");
            Near(go.transform.Find("Model").localScale, odd.Height / 1.70f, odd.Height / 1.70f, odd.Height / 1.70f, "CustomerB scale");
            Check.Equal(odd.DisplayName, plate.DisplayText, "nameplate text after customer rebuild");
            Check.Equal(1, CountModels(go), "still one Model child");
        }

        private static int CountModels(GameObject go)
        {
            int count = 0;
            Transform t = go.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                if (t.GetChild(i).gameObject.name == "Model") count++;
            }
            return count;
        }

        [Test]
        private void ModelPath_HeadBaseScale_IsPreserved_ForBigHead()
        {
            Reset();
            Register("Darlene", MakeModel("Darlene", 0.9f));
            GameObject go = CharacterAssembler.SpawnDarlene(null, Vector3.zero, 0f);
            ProceduralCharacter pc = go.GetComponent<ProceduralCharacter>();
            Check.True(pc.UsesModel, "model used");
            Check.Equal("Head", pc.HeadTransform.gameObject.name, "Head child");
            Check.Equal("Darlene", pc.Renderers[0].gameObject.name, "body is the FBX root");
            // the imported Head local scale is kept as authored (not forced to one) so Big Head multiplies it
            Near(pc.HeadTransform.localScale, 0.9f, 0.9f, 0.9f, "Head base scale preserved from the prefab");
            pc.HeadTransform.localScale = pc.HeadTransform.localScale * 1.5f;
            Near(pc.HeadTransform.localScale, 1.35f, 1.35f, 1.35f, "Big Head multiplies the base scale");
        }

        [Test]
        private void ModelPath_FallbackWhenModelMissing_LogsOncePerKey_AndKeepsProceduralMesh()
        {
            Reset();
            CharacterRecipe darlene = CharacterPresets.Darlene();

            GameObject first = CharacterAssembler.SpawnDarlene(null, Vector3.zero, 0f);
            ProceduralCharacter pc = first.GetComponent<ProceduralCharacter>();
            Check.False(pc.UsesModel, "no model registered -> procedural fallback");
            Check.Equal("Darlene", pc.ModelKey, "ModelKey still reports the key the recipe maps to");
            Check.Equal(null, first.transform.Find("Model"), "no Model child on the fallback path");
            Check.Equal(2, pc.Renderers.Length, "fallback body + head renderers");
            Check.NotNull(first.GetComponent<MeshFilter>().sharedMesh, "procedural body mesh on the root");
            Check.Equal(CharacterMeshBuilder.BuildBody(darlene).TriangleCount * 3, SumSubMesh(first.GetComponent<MeshFilter>().sharedMesh), "procedural body triangles");
            Check.NotNull(first.transform.Find("Head"), "fallback Head child");
            Check.True(ReferenceEquals(pc.HeadTransform, first.transform.Find("Head")), "HeadTransform is the fallback Head");
            Check.InRange(pc.HeadTransform.localPosition.y, 1.68f * darlene.HeightScale - 1e-4f, 1.68f * darlene.HeightScale + 1e-4f, "fallback head pivot");
            Check.Equal("Darlene", first.GetComponentInChildren<CharacterNameplate>(true).DisplayText, "fallback nameplate text");
            Check.Equal(1, NameplateAttacher.Calls.Count, "fallback attaches the nameplate once");

            // the missing-model log is emitted once per key
            int darleneLogs = 0;
            for (int i = 0; i < Debug.Logs.Count; i++)
            {
                if (Debug.Logs[i] == "[CharacterModelLibrary] no imported Blender model for 'Darlene' — using procedural mesh") darleneLogs++;
            }
            Check.Equal(1, darleneLogs, "exactly one missing-model log for Darlene");

            GameObject second = CharacterAssembler.SpawnDarlene(null, Vector3.zero, 0f);
            Check.False(second.GetComponent<ProceduralCharacter>().UsesModel, "second Darlene falls back too");
            int darleneLogsAfter = 0;
            for (int i = 0; i < Debug.Logs.Count; i++)
            {
                if (Debug.Logs[i] == "[CharacterModelLibrary] no imported Blender model for 'Darlene' — using procedural mesh") darleneLogsAfter++;
            }
            Check.Equal(1, darleneLogsAfter, "still exactly one log for Darlene after a second spawn");

            // a different missing key logs once for that key
            CharacterAssembler.SpawnRandy(null, Vector3.zero, 0f);
            int randyLogs = 0;
            for (int i = 0; i < Debug.Logs.Count; i++)
            {
                if (Debug.Logs[i] == "[CharacterModelLibrary] no imported Blender model for 'Randy' — using procedural mesh") randyLogs++;
            }
            Check.Equal(1, randyLogs, "one missing-model log for Randy");

            // every preset + customer seed still builds a usable character with no models at all
            GameObject[] spawned = { CharacterAssembler.SpawnPlayer(null, Vector3.zero, 0f), CharacterAssembler.SpawnShopkeeper(null, Vector3.zero, 0f), CharacterAssembler.SpawnCop(3, null, Vector3.zero, 0f), CharacterAssembler.SpawnCustomer(4, null, Vector3.zero, 0f) };
            for (int i = 0; i < spawned.Length; i++)
            {
                ProceduralCharacter c = spawned[i].GetComponent<ProceduralCharacter>();
                Check.False(c.UsesModel, "fallback " + spawned[i].name);
                Check.True(c.Renderers != null && c.Renderers.Length == 2 && c.Renderers[0] != null && c.Renderers[1] != null, "fallback renderers for " + spawned[i].name);
                Check.NotNull(c.HeadAnchor, "fallback head anchor for " + spawned[i].name);
            }
        }

        [Test]
        private void ModelPath_SwitchBetweenFallbackAndModel_CleansUpTheOtherRepresentation()
        {
            Reset();
            // 1. fallback first, then the model becomes available (Resources cache reset), rebuild
            GameObject go = CharacterAssembler.SpawnDarlene(null, Vector3.zero, 0f);
            ProceduralCharacter pc = go.GetComponent<ProceduralCharacter>();
            Check.False(pc.UsesModel, "starts on the fallback");
            Check.NotNull(go.GetComponent<MeshRenderer>(), "fallback root MeshRenderer");

            Register("Darlene", MakeModel("Darlene"));
            CharacterModelLibrary.ResetCache();
            pc.Rebuild(CharacterPresets.Darlene());
            Check.True(pc.UsesModel, "rebuilt onto the model");
            Check.Equal(1, CountModels(go), "one Model child");
            Check.Equal(null, go.GetComponent<MeshRenderer>(), "fallback root MeshRenderer removed");
            Check.Equal(null, go.GetComponent<MeshFilter>(), "fallback root MeshFilter removed");
            Check.Equal(null, go.transform.Find("Head"), "fallback Head child removed");
            Check.Equal("Head", pc.HeadTransform.gameObject.name, "HeadTransform now the model's Head");
            Check.True(ReferenceEquals(pc.HeadTransform.parent.parent, go.transform.Find("Model")), "model Head sits under Model");
            Check.Equal(2, pc.Renderers.Length, "model renderers");
            Check.Equal("Darlene", pc.Renderers[0].gameObject.name, "Renderers[0] is the model Body");
            Check.Equal(1, CountNameplates(go), "still one nameplate");

            // 2. rebuild model -> fallback (cache reset without registering): procedural mesh comes back
            Resources.Clear();
            CharacterModelLibrary.ResetCache();
            CharacterRecipe darlene = CharacterPresets.Darlene();
            pc.Rebuild(darlene);
            Check.False(pc.UsesModel, "rebuilt back onto the fallback");
            Check.Equal(0, CountModels(go), "Model child removed");
            Check.NotNull(go.GetComponent<MeshRenderer>(), "fallback root MeshRenderer back");
            Check.Equal(CharacterMeshBuilder.BuildBody(darlene).TriangleCount * 3, SumSubMesh(go.GetComponent<MeshFilter>().sharedMesh), "procedural body mesh back");
            Check.True(ReferenceEquals(pc.HeadTransform, go.transform.Find("Head")), "fallback Head back");
            Check.Equal(2, pc.Renderers.Length, "fallback renderers");
            Check.Equal(1, CountNameplates(go), "still one nameplate");
        }

        [Test]
        private void ModelPath_ModelWithoutRenderers_OrHead_FallsBackOrWarns()
        {
            Reset();
            // model with no renderers at all -> treated as missing (fallback + log once)
            Resources.Register(ResourcePath + "Randy", new GameObject("Randy"));
            GameObject randy = CharacterAssembler.SpawnRandy(null, Vector3.zero, 0f);
            ProceduralCharacter pcRandy = randy.GetComponent<ProceduralCharacter>();
            Check.False(pcRandy.UsesModel, "empty model -> procedural fallback");
            Check.Equal(null, randy.transform.Find("Model"), "no Model wrapper left behind for an unusable model");
            Check.NotNull(randy.GetComponent<MeshFilter>().sharedMesh, "procedural mesh built for Randy");
            int randyLogs = 0;
            for (int i = 0; i < Debug.Logs.Count; i++)
            {
                if (Debug.Logs[i] == "[CharacterModelLibrary] no imported Blender model for 'Randy' — using procedural mesh") randyLogs++;
            }
            Check.Equal(1, randyLogs, "unusable model logged as missing once");
            CharacterAssembler.SpawnRandy(null, Vector3.zero, 0f);
            int randyLogs2 = 0;
            for (int i = 0; i < Debug.Logs.Count; i++)
            {
                if (Debug.Logs[i] == "[CharacterModelLibrary] no imported Blender model for 'Randy' — using procedural mesh") randyLogs2++;
            }
            Check.Equal(1, randyLogs2, "still once after a second spawn");

            // model without a Head child -> still used, HeadTransform null, one warning
            Register("Shopkeeper", MakeModel("Shopkeeper", 1f, false));
            GameObject shop = CharacterAssembler.SpawnShopkeeper(null, Vector3.zero, 0f);
            ProceduralCharacter pcShop = shop.GetComponent<ProceduralCharacter>();
            Check.True(pcShop.UsesModel, "headless model still used");
            Check.Equal(1, pcShop.Renderers.Length, "only the body renderer");
            Check.Equal(null, pcShop.HeadTransform, "no Head child -> HeadTransform null");
            Check.NotNull(pcShop.HeadAnchor, "HeadAnchor still built");
            Near(pcShop.HeadAnchor.localPosition, 0f, 1.74f + 0.17f, 0f, "HeadAnchor for headless model");
            int warnings = 0;
            for (int i = 0; i < Debug.Warnings.Count; i++)
            {
                if (Debug.Warnings[i].IndexOf("Shopkeeper", StringComparison.Ordinal) >= 0) warnings++;
            }
            Check.Equal(1, warnings, "one headless warning for Shopkeeper");
            CharacterAssembler.SpawnShopkeeper(null, Vector3.zero, 0f);
            int warnings2 = 0;
            for (int i = 0; i < Debug.Warnings.Count; i++)
            {
                if (Debug.Warnings[i].IndexOf("Shopkeeper", StringComparison.Ordinal) >= 0) warnings2++;
            }
            Check.Equal(1, warnings2, "headless warning only once per key");
        }

        [Test]
        private void ModelPath_RootRendererOrder_IsDeterministic_BodyFirst()
        {
            Reset();
            // Build a model whose child renderers come before the root in traversal is impossible in the
            // depth-first walk (self first), so also check a model with an extra child renderer.
            GameObject model = MakeModel("Cop", 1f, true, "M_");
            GameObject hat = new GameObject("Hat");
            hat.transform.SetParent(model.transform.Find("Head"), false);
            MeshRenderer hatRenderer = hat.AddComponent<MeshRenderer>();
            hatRenderer.sharedMaterials = Mats("M_hat");
            Register("Cop", model);

            GameObject go = CharacterAssembler.SpawnCop(3, null, Vector3.zero, 0f);
            ProceduralCharacter pc = go.GetComponent<ProceduralCharacter>();
            Check.True(pc.UsesModel, "cop model used");
            Check.Equal("Cop", pc.ModelKey, "cop key");
            Check.Equal(3, pc.Renderers.Length, "body + head + extra child renderer");
            Check.Equal("Cop", pc.Renderers[0].gameObject.name, "body first");
            Check.Equal("Head", pc.Renderers[1].gameObject.name, "head second");
            Check.Equal("Hat", pc.Renderers[2].gameObject.name, "extra child renderer after");
            // raw FBX-style material names (M_<role>) are painted too
            ExpectPainted(pc.Renderers[0], 1, CharacterPresets.CopPalette().top, "raw M_top painted");
            Near(go.transform.Find("Model").localScale, 1f, 1f, 1f, "Cop 1.84 == natural 1.84 -> scale 1");
            CharacterNameplate plate = go.GetComponentInChildren<CharacterNameplate>(true);
            Check.NotNull(plate, "cop nameplate");
            Check.Equal(pc.DisplayName, plate.DisplayText, "cop nameplate text");
        }

        [Test]
        private void ModelPath_Botanist_SpawnsRosa_WithSixRenderers_AndWalkAnimator()
        {
            Reset();
            // fallback first (no Botanist model registered): procedural Rosa, no walk animator
            GameObject fb = CharacterAssembler.SpawnBotanist(null, Vector3.zero, 0f);
            ProceduralCharacter pcFb = fb.GetComponent<ProceduralCharacter>();
            Check.Equal("Character_Botanist_Rosa", fb.name, "SpawnBotanist root name");
            Check.Equal(CharacterArchetype.Botanist, pcFb.Archetype, "Botanist archetype on the fallback");
            Check.Equal("Rosa", pcFb.DisplayName, "fallback DisplayName Rosa");
            Check.False(pcFb.UsesModel, "no Botanist model registered -> procedural fallback");
            Check.Equal("Botanist", pcFb.ModelKey, "fallback still reports ModelKey Botanist");
            Check.Equal(null, fb.GetComponent<CharacterWalkAnimator>(), "fallback never gets the walk animator");
            Check.Equal("Rosa", fb.GetComponentInChildren<CharacterNameplate>(true).DisplayText, "fallback nameplate Rosa");

            // model path: Botanist registered as a limbed 6-renderer model (root + Head + LegL/LegR/ArmL/ArmR)
            Register("Botanist", MakeModel("Botanist", 1f, true, null, true, true));
            CharacterModelLibrary.ResetCache();
            GameObject go = CharacterAssembler.SpawnBotanist(null, new Vector3(2f, 0f, 1f), 0f);
            ProceduralCharacter pc = go.GetComponent<ProceduralCharacter>();
            Check.Equal("Character_Botanist_Rosa", go.name, "model-path root name");
            Check.True(pc.UsesModel, "Botanist model used");
            Check.Equal("Botanist", pc.ModelKey, "ModelKey Botanist");
            Check.Equal("Rosa", pc.DisplayName, "DisplayName Rosa");
            Check.True(pc.Recipe.SameAs(CharacterPresets.Botanist()), "recipe is the Botanist preset");
            Check.Equal(6, pc.Renderers.Length, "6 renderers (body + head + LegL + LegR + ArmL + ArmR)");
            Transform wrapper = go.transform.Find("Model");
            Check.NotNull(wrapper, "Model wrapper");
            float expectedScale = pc.Recipe.Height / 1.66f;
            Check.InRange(wrapper.localScale.x, expectedScale - 1e-4f, expectedScale + 1e-4f, "Model scale = recipe.Height / 1.66 (≈ 1)");
            Check.InRange(pc.HeadAnchor.localPosition.y, pc.Recipe.Height + 0.17f - 1e-4f, pc.Recipe.Height + 0.17f + 1e-4f, "HeadAnchor at Height + 0.17 (≈ 1.83)");
            CapsuleCollider col = go.GetComponent<CapsuleCollider>();
            Check.InRange(col.height, 1.659f, 1.661f, "collider height 1.66");
            CharacterWalkAnimator walk = go.GetComponent<CharacterWalkAnimator>();
            Check.NotNull(walk, "Rosa is limbed -> walk animator");
            Check.True(walk.HasLimbs, "HasLimbs");
            Check.Equal(4, walk.LimbCount, "LimbCount 4");
            Check.Equal("LegL,LegR,ArmL,ArmR", walk.LimbNames, "LimbNames");
            Check.True(ReferenceEquals(walk.ModelRoot, wrapper), "animator configured with the Model wrapper");
            ExpectPainted(pc.Renderers[0], 1, "#5E7A8C", "Rosa body top painted with her chambray");
            ExpectPainted(pc.Renderers[1], 1, "#9A8074", "Rosa head hair painted with grey-auburn");
            ExpectUnpainted(pc.Renderers[1], 2, "Rosa head mouth keeps its baked colour");
            CharacterNameplate[] plates = go.GetComponentsInChildren<CharacterNameplate>(true);
            Check.Equal(1, plates.Length, "exactly one nameplate on Rosa");
            Check.Equal("Rosa", plates[0].DisplayText, "nameplate text Rosa");
            walk.Step(0.05f, 1.3f);
            Check.True(walk.Amplitude > 0.29f, "Rosa's animator steps like any limbed model");

            // SpawnArchetype(Botanist) and ForArchetype(Botanist) go through the same preset
            NameplateAttacher.Calls.Clear();
            GameObject viaArchetype = CharacterAssembler.SpawnArchetype(CharacterArchetype.Botanist, 11, null, Vector3.zero, 0f);
            Check.Equal("Character_Botanist_Rosa", viaArchetype.name, "SpawnArchetype(Botanist) root name");
            Check.Equal("Rosa", viaArchetype.GetComponent<ProceduralCharacter>().DisplayName, "SpawnArchetype(Botanist) name");
            Check.Equal(1, NameplateAttacher.Calls.Count, "one nameplate attach for the Botanist");
            Check.Equal(viaArchetype.name + "|Rosa|HeadAnchor", NameplateAttacher.Calls[0], "nameplate call args for Rosa");
        }

        // ---------------------------------------------------------------------------------------------
        //  T-077: ProceduralCharacter + CharacterWalkAnimator on limb-split models
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void ModelPath_LimbedModel_AddsWalkAnimator_AndCountsLimbRenderers()
        {
            Reset();
            Register("CustomerA", MakeModel("CustomerA", 1f, true, null, true, true)); // 4 limbs + head + body = 6 renderers
            Register("Darlene", MakeModel("Darlene", 1f, true, null, true, false));    // legs only + head + body = 4 renderers
            Register("Player", MakeModel("Player"));                                    // no limbs -> 2 renderers
            Register("Randy", MakeModel("Randy"));

            GameObject customer = CharacterAssembler.SpawnCustomer(2, null, Vector3.zero, 0f); // even seed -> CustomerA
            ProceduralCharacter pc = customer.GetComponent<ProceduralCharacter>();
            Check.True(pc.UsesModel, "customer on the model path");
            Check.Equal("CustomerA", pc.ModelKey, "CustomerA model");
            Check.Equal(6, pc.Renderers.Length, "CustomerA: body + head + LegL + LegR + ArmL + ArmR");
            CharacterWalkAnimator walk = customer.GetComponent<CharacterWalkAnimator>();
            Check.NotNull(walk, "limbed model gets a CharacterWalkAnimator on the character root");
            Check.True(walk.HasLimbs, "HasLimbs");
            Check.Equal(4, walk.LimbCount, "LimbCount 4 (LegL, LegR, ArmL, ArmR)");
            Check.Equal("LegL,LegR,ArmL,ArmR", walk.LimbNames, "LimbNames");
            Check.True(ReferenceEquals(walk.ModelRoot, customer.transform.Find("Model")), "animator configured with the Model wrapper");
            Check.Equal(1, customer.GetComponentsInChildren<CharacterWalkAnimator>(true).Length, "exactly one animator");
            float expectedScale = CharacterRecipeGenerator.Customer(2).Height / 1.76f;
            Check.InRange(customer.transform.Find("Model").localScale.x, expectedScale - 1e-4f, expectedScale + 1e-4f, "Model wrapper still scaled to recipe.Height / 1.76");
            // limb renderers carry painted palette roles too (bottom on the legs, top on the arms)
            ExpectPainted(pc.Renderers[2], 0, CharacterRecipeGenerator.Customer(2).Palette.bottom, "LegL painted with the recipe bottom colour");
            ExpectPainted(pc.Renderers[4], 0, CharacterRecipeGenerator.Customer(2).Palette.top, "ArmL painted with the recipe top colour");

            // Darlene-style model: legs only
            GameObject darlene = CharacterAssembler.SpawnDarlene(null, Vector3.zero, 0f);
            ProceduralCharacter pcD = darlene.GetComponent<ProceduralCharacter>();
            Check.Equal(4, pcD.Renderers.Length, "Darlene: body + head + LegL + LegR");
            CharacterWalkAnimator walkD = darlene.GetComponent<CharacterWalkAnimator>();
            Check.NotNull(walkD, "Darlene gets the walk animator (legs)");
            Check.Equal(2, walkD.LimbCount, "Darlene LimbCount 2");
            Check.Equal("LegL,LegR", walkD.LimbNames, "Darlene LimbNames");
            Check.True(walkD.HasLimbs, "Darlene HasLimbs");

            // models without limb children: no animator at all
            GameObject player = CharacterAssembler.SpawnPlayer(null, Vector3.zero, 0f);
            Check.Equal(2, player.GetComponent<ProceduralCharacter>().Renderers.Length, "Player: body + head only");
            Check.Equal(null, player.GetComponent<CharacterWalkAnimator>(), "Player (no limbs) gets no walk animator");
            GameObject randy = CharacterAssembler.SpawnRandy(null, Vector3.zero, 0f);
            Check.Equal(2, randy.GetComponent<ProceduralCharacter>().Renderers.Length, "Randy: body + head only");
            Check.Equal(null, randy.GetComponent<CharacterWalkAnimator>(), "Randy (no limbs) gets no walk animator");
        }

        [Test]
        private void ModelPath_Rebuild_ReconfiguresOrClearsTheWalkAnimator()
        {
            Reset();
            Register("CustomerA", MakeModel("CustomerA", 1f, true, null, true, true));
            Register("CustomerB", MakeModel("CustomerB", 1f, true, null, true, true));
            Register("Darlene", MakeModel("Darlene", 1f, true, null, true, false));
            Register("Shopkeeper", MakeModel("Shopkeeper")); // no limbs

            GameObject go = CharacterAssembler.SpawnCustomer(2, null, Vector3.zero, 0f); // CustomerA, 4 limbs
            ProceduralCharacter pc = go.GetComponent<ProceduralCharacter>();
            CharacterWalkAnimator walk = go.GetComponent<CharacterWalkAnimator>();
            Check.NotNull(walk, "animator on CustomerA");
            Check.Equal(4, walk.LimbCount, "4 limbs initially");
            Transform firstModel = go.transform.Find("Model");

            // CustomerA -> Darlene: same animator component, reconfigured to the new Model wrapper, 2 limbs
            pc.Rebuild(CharacterPresets.Darlene());
            Check.True(ReferenceEquals(walk, go.GetComponent<CharacterWalkAnimator>()), "same animator component after Rebuild");
            Check.Equal(1, go.GetComponentsInChildren<CharacterWalkAnimator>(true).Length, "still exactly one animator after Rebuild");
            Check.Equal("Darlene", pc.ModelKey, "rebuilt to Darlene");
            Check.Equal(4, pc.Renderers.Length, "Darlene: body + head + LegL + LegR");
            Check.True(walk.HasLimbs, "HasLimbs after rebuild to Darlene");
            Check.Equal(2, walk.LimbCount, "Darlene LimbCount 2 after Rebuild");
            Check.Equal("LegL,LegR", walk.LimbNames, "Darlene LimbNames after Rebuild");
            Check.False(ReferenceEquals(firstModel, walk.ModelRoot), "animator reconfigured to the new Model wrapper");
            Check.True(ReferenceEquals(walk.ModelRoot, go.transform.Find("Model")), "ModelRoot is the current Model child");
            Check.Equal(1, CountModels(go), "exactly one Model child after Rebuild");
            walk.Step(0.05f, 1.3f);
            Check.True(walk.Amplitude > 0.29f, "reconfigured animator starts a fresh ramp (amplitude 0.3)");
            Check.True(Quaternion.Angle(walk.ModelRoot.Find("Darlene").Find("LegL").localRotation, Quaternion.identity) > 0.5f, "Darlene LegL swings after rebuild");

            // Darlene -> Shopkeeper (no limbs): the same animator is re-bound to the Root + Head for the idle
            // layer only (alive-NPC pass): HasLimbs false, the walk layer is inert (no amplitude / phase /
            // lean) and only the bounded idle breathing + micro sway moves the Model wrapper / Head.
            pc.Rebuild(CharacterPresets.Shopkeeper());
            Check.Equal(2, pc.Renderers.Length, "Shopkeeper: body + head only");
            Check.True(ReferenceEquals(walk, go.GetComponent<CharacterWalkAnimator>()), "animator component kept and re-bound on a limb-less model");
            Check.False(walk.HasLimbs, "HasLimbs false after rebuild to a limb-less model");
            Check.Equal(0, walk.LimbCount, "LimbCount 0 after rebuild to a limb-less model");
            Check.Equal(string.Empty, walk.LimbNames, "LimbNames empty after rebuild to a limb-less model");
            Check.True(ReferenceEquals(walk.ModelRoot, go.transform.Find("Model")), "limb-less model: animator bound to the new Model wrapper (idle breathing)");
            Check.True(ReferenceEquals(walk.HeadTransform, walk.ModelRoot.GetChild(0).Find("Head")), "limb-less model: animator bound to the FBX Head child (idle head motion)");
            Vector3 posBefore = walk.ModelRoot.localPosition;
            Quaternion rotBefore = walk.ModelRoot.localRotation;
            Vector3 headPosBefore = walk.HeadTransform.localPosition;
            float phaseBefore = walk.Phase;
            walk.Step(0.05f, 1.3f);
            Check.Equal(0f, walk.Amplitude, "limb-less model: walk layer inert (no amplitude)");
            Check.Equal(phaseBefore, walk.Phase, "limb-less model: no walk phase advance");
            float breathDy = walk.ModelRoot.localPosition.y - posBefore.y;
            Check.InRange(Math.Abs(breathDy), 0f, CharacterAnimRules.ChestBreathMeters + 1e-4f, "limb-less model: Model y moves only by the bounded idle breathing");
            // (alive-NPC idle life: lateral weight shift lives on local X, bounded by TorsoSwayMeters = 0.0035 m)
            Check.InRange(Math.Abs(walk.ModelRoot.localPosition.x - posBefore.x), 0f, CharacterAnimRules.TorsoSwayMeters + 1e-5f, "idle lateral weight shift stays inside +-0.35 cm (x)");
            Check.InRange(Math.Abs(walk.ModelRoot.localPosition.z - posBefore.z), 0f, 1e-5f, "idle breathing is vertical (z)");
            Check.True(Quaternion.Angle(walk.ModelRoot.localRotation, rotBefore) > 0f || Math.Abs(breathDy) > 0f || walk.HeadTransform.localPosition.y != headPosBefore.y, "idle layer is alive on the limb-less model");
            Check.InRange(Quaternion.Angle(walk.ModelRoot.localRotation, rotBefore), 0f, 1.8f, "no 3.5 deg walk lean on a limb-less model (micro sway + <= 0.5 deg weight-shift roll only)");
            Check.InRange(Math.Abs(walk.HeadTransform.localPosition.y - headPosBefore.y), 0f, CharacterAnimRules.HeadBobMeters + 1e-4f, "Head bob stays within its 4 mm budget");

            // -> CustomerB (4 limbs again): reconfigured on the same component
            pc.Rebuild(CharacterRecipeGenerator.Customer(5));
            Check.Equal("CustomerB", pc.ModelKey, "CustomerB model");
            Check.Equal(6, pc.Renderers.Length, "CustomerB: 6 renderers");
            Check.Equal(1, go.GetComponentsInChildren<CharacterWalkAnimator>(true).Length, "still one animator");
            Check.True(walk.HasLimbs, "CustomerB HasLimbs after Rebuild");
            Check.Equal(4, walk.LimbCount, "CustomerB LimbCount 4 after Rebuild");
            Check.Equal("LegL,LegR,ArmL,ArmR", walk.LimbNames, "CustomerB LimbNames after Rebuild");
        }

        [Test]
        private void ModelPath_FallbackNeverAddsWalkAnimator_AndModelToFallbackClearsIt()
        {
            Reset();
            // pure fallback (no models registered at all): no animator is ever added
            GameObject fb = CharacterAssembler.SpawnDarlene(null, Vector3.zero, 0f);
            ProceduralCharacter pcFb = fb.GetComponent<ProceduralCharacter>();
            Check.False(pcFb.UsesModel, "fallback build");
            Check.Equal(null, fb.GetComponent<CharacterWalkAnimator>(), "procedural fallback gets no walk animator");

            // model with limbs -> fallback (models removed): the stale animator is detached and inert
            Register("Darlene", MakeModel("Darlene", 1f, true, null, true, false));
            CharacterModelLibrary.ResetCache();
            GameObject go = CharacterAssembler.SpawnDarlene(null, Vector3.zero, 0f);
            ProceduralCharacter pc = go.GetComponent<ProceduralCharacter>();
            CharacterWalkAnimator walk = go.GetComponent<CharacterWalkAnimator>();
            Check.True(pc.UsesModel, "model path first");
            Check.NotNull(walk, "limbed model has the animator");
            Check.True(walk.HasLimbs, "HasLimbs before fallback");

            Resources.Clear();
            CharacterModelLibrary.ResetCache();
            pc.Rebuild(CharacterPresets.Darlene());
            Check.False(pc.UsesModel, "rebuilt onto the procedural fallback");
            Check.Equal(2, pc.Renderers.Length, "fallback body + head renderers");
            Check.Equal(0, CountModels(go), "Model child removed");
            Check.NotNull(go.GetComponent<MeshFilter>(), "procedural body MeshFilter back");
            Check.False(walk.HasLimbs, "stale animator detached on the fallback path (HasLimbs false)");
            Check.Equal(0, walk.LimbCount, "stale animator LimbCount 0");
            Check.Equal(null, walk.ModelRoot, "stale animator ModelRoot null");
            walk.Step(0.05f, 1.3f);
            Check.Equal(0f, walk.Amplitude, "stale animator inert on the fallback path");
            walk.ResetPose();
        }

        private static int CountNameplates(GameObject go)
        {
            int count = 0;
            Transform t = go.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                Transform child = t.GetChild(i);
                if (child.gameObject.name == NameplateAttacher.NameplateObjectName || child.gameObject.GetComponent<CharacterNameplate>() != null) count++;
            }
            return count;
        }

        private static int SumSubMesh(Mesh mesh)
        {
            if (mesh == null || mesh.subMeshTriangles == null) return 0;
            int sum = 0;
            for (int s = 0; s < mesh.subMeshTriangles.Length; s++)
            {
                if (mesh.subMeshTriangles[s] != null) sum += mesh.subMeshTriangles[s].Length;
            }
            return sum;
        }
    }
}
