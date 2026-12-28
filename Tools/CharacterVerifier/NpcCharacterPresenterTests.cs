// Leap 1 (L3+L4): NpcCharacterPresenter custom-recipe mode — named recruits / NPCs built from the
// seeded character models (CharacterRecipeGenerator.ForArchetype + custom name + optional clamped
// height), spawned through CharacterAssembler.Spawn. Runs the REAL NpcCharacterPresenter.cs against
// the stubs in UnityStubs.cs (no Unity here: the Awake / GameObject lifecycle is the stub's).
using UnityEngine;
using Underlord.Gameplay;
using Underlord.Gameplay.Characters;
using Underlord.Gameplay.Characters.Nameplates;

namespace Underlord.CharacterVerifier
{
    public class NpcCharacterPresenterTests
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

        private static Material[] Mats(params string[] names)
        {
            Material[] arr = new Material[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                Material m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                m.name = names[i];
                arr[i] = m;
            }
            return arr;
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

        /// <summary>Fake imported FBX (same shape as the real ones): root "&lt;key&gt;" body, "Head" child, optional LegL/LegR/ArmL/ArmR.</summary>
        private static GameObject MakeModel(string key, bool limbs, bool arms)
        {
            string prefix = "M_" + key + "_";
            GameObject root = new GameObject(key);
            MeshRenderer body = root.AddComponent<MeshRenderer>();
            body.sharedMaterials = Mats(prefix + "skin", prefix + "top", prefix + "topAccent", prefix + "eye");
            GameObject head = new GameObject("Head");
            head.transform.SetParent(root.transform, false);
            head.transform.localPosition = new Vector3(0f, 1.50f, 0f);
            MeshRenderer headRenderer = head.AddComponent<MeshRenderer>();
            headRenderer.sharedMaterials = Mats(prefix + "skin", prefix + "hair", prefix + "mouth");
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

        private static void Register(string key, GameObject model)
        {
            Resources.Register(ResourcePath + key, model);
        }

        private static void RegisterCustomers()
        {
            Register("CustomerA", MakeModel("CustomerA", true, true));
            Register("CustomerB", MakeModel("CustomerB", true, true));
        }

        /// <summary>Inactive root + presenter + ConfigureCustom + activation (the scene-builder pattern: Awake builds once).</summary>
        private static NpcCharacterPresenter SpawnCustom(string rootName, CharacterArchetype archetype, int seed, string displayName, float height, Vector3 position = default(Vector3), float yawDeg = 0f, float yawOffset = 0f, bool activate = true)
        {
            GameObject root = new GameObject(rootName);
            root.transform.position = position;
            root.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            root.SetActive(false);
            NpcCharacterPresenter presenter = root.AddComponent<NpcCharacterPresenter>();
            presenter.ConfigureCustom(archetype, seed, displayName, height, yawOffset);
            if (activate) root.SetActive(true);
            return presenter;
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
            Color expected = CharacterPalette.ToColor(hex);
            Check.InRange(c.r, expected.r - 1e-4f, expected.r + 1e-4f, what + " r (" + hex + ")");
            Check.InRange(c.g, expected.g - 1e-4f, expected.g + 1e-4f, what + " g (" + hex + ")");
            Check.InRange(c.b, expected.b - 1e-4f, expected.b + 1e-4f, what + " b (" + hex + ")");
            Check.Equal(1f, c.a, what + " alpha");
        }

        private static int CountNameplates(GameObject go)
        {
            return go.GetComponentsInChildren<CharacterNameplate>(true).Length;
        }

        private static int CountCharacterChildren(GameObject go)
        {
            int count = 0;
            Transform t = go.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                if (t.GetChild(i).gameObject.name.StartsWith("Character_", System.StringComparison.Ordinal)) count++;
            }
            return count;
        }

        // ---------------------------------------------------------------------------------------------
        //  custom-recipe mode
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void Presenter_CustomMode_SpawnsSeededModel_WithCustomNameplate_AndRecipe()
        {
            Reset();
            RegisterCustomers();
            Vector3 pos = new Vector3(3f, 0f, -2f);
            NpcCharacterPresenter presenter = SpawnCustom("Recruit_Mick", CharacterArchetype.Customer, 14, "Mick", 1.78f, pos);

            Check.True(presenter.UseCustomRecipe, "custom mode on");
            Check.Equal(CharacterArchetype.Customer, presenter.CustomArchetype, "custom archetype stored");
            Check.Equal(14, presenter.CustomSeed, "custom seed stored");
            Check.Equal("Mick", presenter.CustomDisplayName, "custom name stored");
            Check.Equal(1.78f, presenter.CustomHeight, "custom height stored");

            ProceduralCharacter pc = presenter.Character;
            Check.NotNull(pc, "presenter.Character after Awake");
            GameObject body = pc.gameObject;
            Check.Equal("Recruit_Mick", presenter.gameObject.name, "presenter root keeps its name");
            Check.Equal(null, presenter.gameObject.GetComponent<ProceduralCharacter>(), "custom mode spawns a child body (no ProceduralCharacter on the root)");
            Check.True(ReferenceEquals(body.transform.parent, presenter.transform), "body is a child of the NPC root");
            Check.Equal("Character_Customer_Mick", body.name, "body root name uses the custom name");
            Check.InRange(body.transform.position.x, pos.x - 1e-4f, pos.x + 1e-4f, "body at the root position x");
            Check.InRange(body.transform.position.z, pos.z - 1e-4f, pos.z + 1e-4f, "body at the root position z");

            Check.Equal("Mick", pc.DisplayName, "custom DisplayName");
            Check.False(pc.IsPlayer, "recruit is not the player");
            Check.Equal(CharacterArchetype.Customer, pc.Archetype, "archetype Customer");
            Check.Equal(14, pc.Recipe.Seed, "seed kept on the recipe");
            Check.True(pc.UsesModel, "seeded spawn uses the model path");
            Check.Equal("CustomerA", pc.ModelKey, "seed 14 (even) -> CustomerA model");
            Check.Equal(6, pc.Renderers.Length, "CustomerA: 6 renderers (body + head + LegL + LegR + ArmL + ArmR)");
            CharacterWalkAnimator walk = body.GetComponent<CharacterWalkAnimator>();
            Check.NotNull(walk, "4-limb model -> walk animator");
            Check.Equal(4, walk.LimbCount, "4 limbs");

            // recipe = CharacterRecipeGenerator.Customer(14) + name "Mick" + height 1.78
            CharacterRecipe expected = CharacterRecipeGenerator.Customer(14);
            expected.DisplayName = "Mick";
            expected.HeightScale = CharacterPresets.HeightScaleFor(1.78f);
            Check.True(pc.Recipe.SameAs(expected), "recipe == Customer(14) with DisplayName Mick and HeightScale(1.78)");
            Check.InRange(pc.Height, 1.779f, 1.781f, "height overridden to 1.78 m");
            Check.InRange(body.GetComponent<CapsuleCollider>().height, 1.779f, 1.781f, "collider height 1.78");
            Check.InRange(pc.HeadAnchor.localPosition.y, 1.78f + 0.17f - 1e-3f, 1.78f + 0.17f + 1e-3f, "HeadAnchor at 1.78 + 0.17");
            Transform model = body.transform.Find("Model");
            Check.NotNull(model, "Model child");
            Check.InRange(model.localScale.x, 1.78f / 1.76f - 1e-3f, 1.78f / 1.76f + 1e-3f, "Model scale = recipe.Height / 1.76");
            Check.InRange(model.localScale.y, model.localScale.x - 1e-5f, model.localScale.x + 1e-5f, "uniform scale y");
            Check.InRange(model.localScale.z, model.localScale.x - 1e-5f, model.localScale.x + 1e-5f, "uniform scale z");

            // nameplate: attached once by the spawn path, text = the custom name
            CharacterNameplate[] plates = body.GetComponentsInChildren<CharacterNameplate>(true);
            Check.Equal(1, plates.Length, "exactly one nameplate");
            Check.Equal("Mick", plates[0].DisplayText, "nameplate text is the custom name");
            Check.Equal(1, NameplateAttacher.Calls.Count, "Attach called once");
            Check.Equal("Character_Customer_Mick|Mick|HeadAnchor", NameplateAttacher.Calls[0], "Attach args: body | Mick | HeadAnchor");

            // palette: the seeded customer palette is painted on the model's palette-role slots
            ExpectPainted(pc.Renderers[0], 1, expected.Palette.top, "top slot painted with the seeded palette");
            ExpectPainted(pc.Renderers[1], 1, expected.Palette.hair, "hair slot painted with the seeded palette");
            bool eyeHas;
            BlockColor(pc.Renderers[0], 3, out eyeHas);
            Check.False(eyeHas, "non-palette eye slot keeps its baked colour");
        }

        [Test]
        private void Presenter_CustomMode_SeededDeterminism_AndSeedParity()
        {
            Reset();
            RegisterCustomers();
            NpcCharacterPresenter a1 = SpawnCustom("Mick_A", CharacterArchetype.Customer, 14, "Mick", 1.78f);
            NpcCharacterPresenter a2 = SpawnCustom("Mick_B", CharacterArchetype.Customer, 14, "Mick", 1.78f);
            ProceduralCharacter pa1 = a1.Character, pa2 = a2.Character;
            Check.True(pa1.Recipe.SameAs(pa2.Recipe), "same archetype+seed+name+height -> identical recipe");
            Check.Equal(pa1.ModelKey, pa2.ModelKey, "same model key");
            Check.Equal("CustomerA", pa1.ModelKey, "seed 14 even -> CustomerA");
            Check.Equal(pa1.Recipe.Palette.top, pa2.Recipe.Palette.top, "same palette top");
            Check.Equal(pa1.Recipe.Build, pa2.Recipe.Build, "same build part");
            Check.Equal(pa1.Recipe.Hat, pa2.Recipe.Hat, "same hat part");
            bool h1, h2;
            Color c1 = BlockColor(pa1.Renderers[0], 1, out h1), c2 = BlockColor(pa2.Renderers[0], 1, out h2);
            Check.Equal(c1.r, c2.r, "same painted top r");
            Check.Equal(c1.g, c2.g, "same painted top g");
            Check.Equal(c1.b, c2.b, "same painted top b");
            Check.Equal(2, NameplateAttacher.Calls.Count, "one nameplate attach per spawned recruit");

            // seed parity picks the model: odd -> CustomerB
            NpcCharacterPresenter odd = SpawnCustom("June_C", CharacterArchetype.Customer, 25, "June", 1.64f);
            ProceduralCharacter pOdd = odd.Character;
            Check.Equal("CustomerB", pOdd.ModelKey, "seed 25 odd -> CustomerB model");
            Check.False(pOdd.Recipe.SameAs(pa1.Recipe), "different seed -> different recipe");
            Check.Equal(6, pOdd.Renderers.Length, "CustomerB: 6 renderers");
            Check.Equal("June", pOdd.DisplayName, "custom name on the odd-seed recruit");
            Check.InRange(pOdd.Height, 1.639f, 1.641f, "June 1.64 m");

            // same parity, different seed -> different recipe (parts/palette), still CustomerA
            NpcCharacterPresenter otherEven = SpawnCustom("Tobias_D", CharacterArchetype.Customer, 12, "Tobias", 1.92f);
            ProceduralCharacter pEven2 = otherEven.Character;
            Check.Equal("CustomerA", pEven2.ModelKey, "seed 12 even -> CustomerA model");
            Check.False(pEven2.Recipe.SameAs(pa1.Recipe), "seed 12 != seed 14 recipe");
            Check.False(pEven2.Recipe.Palette.top == pa1.Recipe.Palette.top && pEven2.Recipe.Build == pa1.Recipe.Build && pEven2.Recipe.Hat == pa1.Recipe.Hat, "seeds 12 and 14 differ in look");

            // pure builder is deterministic too
            CharacterRecipe r1 = NpcCharacterPresenter.BuildCustomRecipe(CharacterArchetype.Customer, 14, "Mick", 1.78f);
            CharacterRecipe r2 = NpcCharacterPresenter.BuildCustomRecipe(CharacterArchetype.Customer, 14, "Mick", 1.78f);
            Check.True(r1.SameAs(r2), "BuildCustomRecipe deterministic");
            Check.Equal("Mick", r1.DisplayName, "BuildCustomRecipe name");
        }

        [Test]
        private void Presenter_CustomHeight_ClampsAndZeroKeepsGeneratedHeight()
        {
            Reset();
            RegisterCustomers();

            // pure builder: clamp 1.50 .. 1.95, 0 / negative / NaN keep the generated height
            Check.InRange(NpcCharacterPresenter.BuildCustomRecipe(CharacterArchetype.Customer, 14, "Mick", 2.40f).Height, 1.949f, 1.951f, "2.40 clamps to 1.95");
            Check.InRange(NpcCharacterPresenter.BuildCustomRecipe(CharacterArchetype.Customer, 14, "Mick", 1.20f).Height, 1.499f, 1.501f, "1.20 clamps to 1.50");
            Check.InRange(NpcCharacterPresenter.BuildCustomRecipe(CharacterArchetype.Customer, 14, "Mick", 1.50f).Height, 1.499f, 1.501f, "1.50 stays 1.50");
            Check.InRange(NpcCharacterPresenter.BuildCustomRecipe(CharacterArchetype.Customer, 14, "Mick", 1.95f).Height, 1.949f, 1.951f, "1.95 stays 1.95");
            Check.InRange(NpcCharacterPresenter.BuildCustomRecipe(CharacterArchetype.Customer, 14, "Mick", 1.78f).Height, 1.779f, 1.781f, "1.78 stays 1.78");
            Check.Equal(CharacterPresets.HeightScaleFor(1.78f), NpcCharacterPresenter.BuildCustomRecipe(CharacterArchetype.Customer, 14, "Mick", 1.78f).HeightScale, "HeightScale == HeightScaleFor(clamped)");
            Check.Equal(1.50f, NpcCharacterPresenter.CustomMinHeight, "CustomMinHeight 1.50");
            Check.Equal(1.95f, NpcCharacterPresenter.CustomMaxHeight, "CustomMaxHeight 1.95");

            Check.InRange(NpcCharacterPresenter.BuildCustomRecipe(CharacterArchetype.Customer, 14, "Mick", 0f).Height, 1.579f, 1.581f, "0 keeps the seeded customer height (seed 14 -> 1.58)");
            Check.InRange(NpcCharacterPresenter.BuildCustomRecipe(CharacterArchetype.Customer, 14, "Mick", -1f).Height, 1.579f, 1.581f, "negative keeps the generated height");
            Check.InRange(NpcCharacterPresenter.BuildCustomRecipe(CharacterArchetype.Customer, 14, "Mick", float.NaN).Height, 1.579f, 1.581f, "NaN keeps the generated height");
            Check.InRange(NpcCharacterPresenter.BuildCustomRecipe(CharacterArchetype.Customer, 14, "Mick", float.PositiveInfinity).Height, 1.949f, 1.951f, "+infinity clamps to 1.95");
            Check.InRange(NpcCharacterPresenter.BuildCustomRecipe(CharacterArchetype.Customer, 300, "Mick", 0f).Height, 1.589f, 1.591f, "seed 300 generated height 1.59 kept");
            Check.InRange(NpcCharacterPresenter.BuildCustomRecipe(CharacterArchetype.Cop, 3, "Tobias", 0f).Height, 1.839f, 1.841f, "Cop keeps its generated 1.84");
            Check.InRange(NpcCharacterPresenter.BuildCustomRecipe(CharacterArchetype.Botanist, 0, "", 0f).Height, 1.659f, 1.661f, "Botanist keeps 1.66");
            Check.InRange(NpcCharacterPresenter.BuildCustomRecipe(CharacterArchetype.Darlene, 0, "Dee", 0f).Height, 1.679f, 1.681f, "Darlene keeps 1.68");
            Check.InRange(NpcCharacterPresenter.BuildCustomRecipe(CharacterArchetype.Darlene, 0, "Dee", 1.60f).Height, 1.599f, 1.601f, "Darlene override 1.60");
            Check.Equal("Dee", NpcCharacterPresenter.BuildCustomRecipe(CharacterArchetype.Darlene, 0, "Dee", 0f).DisplayName, "Darlene named Dee");
            Check.Equal("Rosa", NpcCharacterPresenter.BuildCustomRecipe(CharacterArchetype.Botanist, 0, "", 0f).DisplayName, "Botanist blank name stays Rosa");

            // through the presenter: clamped height drives collider, anchor and the model scale
            NpcCharacterPresenter tall = SpawnCustom("Recruit_Tall", CharacterArchetype.Customer, 12, "Tobias", 2.40f);
            ProceduralCharacter pTall = tall.Character;
            Check.InRange(pTall.Height, 1.949f, 1.951f, "presenter clamps 2.40 -> 1.95");
            Check.InRange(pTall.gameObject.GetComponent<CapsuleCollider>().height, 1.949f, 1.951f, "collider 1.95");
            Check.InRange(pTall.HeadAnchor.localPosition.y, 1.95f + 0.17f - 1e-3f, 1.95f + 0.17f + 1e-3f, "anchor at 1.95 + 0.17");
            Check.InRange(pTall.gameObject.transform.Find("Model").localScale.x, 1.95f / 1.76f - 1e-3f, 1.95f / 1.76f + 1e-3f, "CustomerA model scaled to 1.95 / 1.76");

            NpcCharacterPresenter small = SpawnCustom("Recruit_Small", CharacterArchetype.Customer, 25, "June", 1.10f);
            ProceduralCharacter pSmall = small.Character;
            Check.InRange(pSmall.Height, 1.499f, 1.501f, "presenter clamps 1.10 -> 1.50");
            Check.InRange(pSmall.HeadAnchor.localPosition.y, 1.50f + 0.17f - 1e-3f, 1.50f + 0.17f + 1e-3f, "anchor at 1.50 + 0.17");
            Check.InRange(pSmall.gameObject.transform.Find("Model").localScale.x, 1.50f / 1.70f - 1e-3f, 1.50f / 1.70f + 1e-3f, "CustomerB model scaled to 1.50 / 1.70");

            NpcCharacterPresenter plain = SpawnCustom("Recruit_Plain", CharacterArchetype.Customer, 14, "Mick", 0f);
            ProceduralCharacter pPlain = plain.Character;
            Check.InRange(pPlain.Height, 1.579f, 1.581f, "customHeight 0 -> generated height 1.58");
            Check.InRange(pPlain.gameObject.transform.Find("Model").localScale.x, 1.58f / 1.76f - 1e-3f, 1.58f / 1.76f + 1e-3f, "CustomerA model scaled to 1.58 / 1.76");
        }

        [Test]
        private void Presenter_CustomMode_OtherArchetypes_MapToTheirModels()
        {
            Reset();
            RegisterCustomers();
            Register("Cop", MakeModel("Cop", true, true));
            Register("Botanist", MakeModel("Botanist", true, true));
            Register("Darlene", MakeModel("Darlene", true, false));
            Register("Randy", MakeModel("Randy", false, false));

            // Tobias on the Cop model (custom name overrides the officer name); blank name keeps the officer name
            NpcCharacterPresenter cop = SpawnCustom("Recruit_Tobias", CharacterArchetype.Cop, 3, "Tobias", 1.90f);
            ProceduralCharacter pcCop = cop.Character;
            Check.Equal("Cop", pcCop.ModelKey, "Cop archetype -> Cop model");
            Check.Equal("Tobias", pcCop.DisplayName, "custom name overrides the generated officer name");
            Check.Equal("Character_Cop_Tobias", pcCop.gameObject.name, "body root name");
            Check.Equal("Tobias", pcCop.gameObject.GetComponentInChildren<CharacterNameplate>(true).DisplayText, "nameplate Tobias");
            Check.Equal(6, pcCop.Renderers.Length, "Cop model 6 renderers");
            Check.Equal(4, pcCop.gameObject.GetComponent<CharacterWalkAnimator>().LimbCount, "Cop 4 limbs");
            Check.InRange(pcCop.Height, 1.899f, 1.901f, "Tobias 1.90");

            CharacterRecipe copDefault = CharacterRecipeGenerator.ForArchetype(CharacterArchetype.Cop, 3);
            Check.True(copDefault.DisplayName.StartsWith("Officer ", System.StringComparison.Ordinal), "Cop seed 3 generates an officer name");
            NpcCharacterPresenter copBlank = SpawnCustom("Recruit_Officer", CharacterArchetype.Cop, 3, "", 0f);
            Check.Equal(copDefault.DisplayName, copBlank.Character.DisplayName, "blank name keeps the generated officer name");
            Check.Equal(copDefault.DisplayName, copBlank.Character.gameObject.GetComponentInChildren<CharacterNameplate>(true).DisplayText, "blank name -> officer nameplate");
            Check.InRange(copBlank.Character.Height, 1.839f, 1.841f, "Cop generated height 1.84 kept");

            // Botanist (Rosa) with a custom name and default name
            NpcCharacterPresenter rosaNamed = SpawnCustom("Recruit_Vivian", CharacterArchetype.Botanist, 0, "Vivian", 1.70f);
            Check.Equal("Botanist", rosaNamed.Character.ModelKey, "Botanist archetype -> Botanist model");
            Check.Equal("Vivian", rosaNamed.Character.DisplayName, "Botanist preset can carry a custom name");
            Check.Equal("Rosa", SpawnCustom("Recruit_Rosa", CharacterArchetype.Botanist, 0, "", 0f).Character.DisplayName, "blank Botanist name stays Rosa");
            Check.Equal(6, rosaNamed.Character.Renderers.Length, "Botanist 6 renderers");
            Check.InRange(rosaNamed.Character.Height, 1.699f, 1.701f, "Vivian 1.70 on the Botanist body");

            // Darlene (legs only, 4 renderers) and Randy (static, 2 renderers, no walk animator)
            NpcCharacterPresenter dee = SpawnCustom("Recruit_Dee", CharacterArchetype.Darlene, 0, "Dee", 1.60f);
            ProceduralCharacter pcDee = dee.Character;
            Check.Equal("Darlene", pcDee.ModelKey, "Darlene archetype -> Darlene model");
            Check.Equal("Dee", pcDee.DisplayName, "Darlene body with a custom name");
            Check.Equal(4, pcDee.Renderers.Length, "Darlene 4 renderers");
            CharacterWalkAnimator deeWalk = pcDee.gameObject.GetComponent<CharacterWalkAnimator>();
            Check.NotNull(deeWalk, "Darlene walk animator");
            Check.Equal(2, deeWalk.LimbCount, "Darlene 2 limbs");
            Check.InRange(pcDee.Height, 1.599f, 1.601f, "Dee 1.60");

            NpcCharacterPresenter bigRandy = SpawnCustom("Recruit_Randy", CharacterArchetype.Randy, 0, "Big Randy", 0f);
            ProceduralCharacter pcRandy = bigRandy.Character;
            Check.Equal("Randy", pcRandy.ModelKey, "Randy archetype -> Randy model");
            Check.Equal("Big Randy", pcRandy.DisplayName, "Randy with a custom name");
            Check.Equal(2, pcRandy.Renderers.Length, "Randy 2 renderers");
            Check.Equal(null, pcRandy.gameObject.GetComponent<CharacterWalkAnimator>(), "Randy has no limb meshes -> no walk animator");
            Check.InRange(pcRandy.Height, 1.799f, 1.801f, "Randy generated 1.80 kept");
        }

        [Test]
        private void Presenter_CustomMode_CustomNameBlankOrWhitespace_KeepsGeneratedName_AndTrims()
        {
            Reset();
            RegisterCustomers();
            CharacterRecipe generated = CharacterRecipeGenerator.Customer(14);
            Check.False(string.IsNullOrEmpty(generated.DisplayName), "generator always names a customer");

            NpcCharacterPresenter empty = SpawnCustom("Recruit_Empty", CharacterArchetype.Customer, 14, "", 0f);
            Check.Equal(generated.DisplayName, empty.Character.DisplayName, "empty custom name keeps the generated customer name");
            Check.Equal(generated.DisplayName, empty.Character.gameObject.GetComponentInChildren<CharacterNameplate>(true).DisplayText, "nameplate shows the generated name");
            Check.Equal("Character_Customer_" + generated.DisplayName, empty.Character.gameObject.name, "body root name uses the generated name");

            NpcCharacterPresenter blank = SpawnCustom("Recruit_Blank", CharacterArchetype.Customer, 14, "   ", 0f);
            Check.Equal(generated.DisplayName, blank.Character.DisplayName, "whitespace custom name keeps the generated name");

            NpcCharacterPresenter nullName = SpawnCustom("Recruit_Null", CharacterArchetype.Customer, 14, null, 0f);
            Check.Equal(generated.DisplayName, nullName.Character.DisplayName, "null custom name keeps the generated name");
            Check.Equal(string.Empty, nullName.CustomDisplayName, "null is stored as an empty custom name");

            NpcCharacterPresenter padded = SpawnCustom("Recruit_Padded", CharacterArchetype.Customer, 14, "  Mick  ", 0f);
            Check.Equal("Mick", padded.Character.DisplayName, "custom name is trimmed");
            Check.Equal("Mick", padded.Character.gameObject.GetComponentInChildren<CharacterNameplate>(true).DisplayText, "trimmed name on the nameplate");
            Check.Equal("Mick", NpcCharacterPresenter.BuildCustomRecipe(CharacterArchetype.Customer, 14, "  Mick  ", 0f).DisplayName, "BuildCustomRecipe trims");

            // a recipe whose DisplayName is literally blank still resolves to the role fallback on the nameplate
            Check.Equal("Regular", CharacterNames.Resolve("", CharacterArchetype.Customer), "blank customer display name -> Regular fallback");
            Check.Equal("Night cop", CharacterNames.Resolve("   ", CharacterArchetype.Cop), "blank cop display name -> Night cop fallback");
            Check.Equal(generated.DisplayName, CharacterNames.Resolve(NpcCharacterPresenter.BuildCustomRecipe(CharacterArchetype.Customer, 14, "", 0f).DisplayName, CharacterArchetype.Customer), "generated name is non-blank and resolves to itself");
        }

        [Test]
        private void Presenter_CustomMode_RespectsParentPosition_Yaw_AndYawOffset()
        {
            Reset();
            RegisterCustomers();
            Register("Darlene", MakeModel("Darlene", true, false));

            Vector3 pos = new Vector3(3f, 0.1f, -2f);
            NpcCharacterPresenter custom = SpawnCustom("Recruit_Yaw", CharacterArchetype.Customer, 14, "Mick", 1.78f, pos, 40f, 15f);
            Transform body = custom.Character.transform;
            Check.True(ReferenceEquals(body.parent, custom.transform), "body parented to the presenter root");
            Check.InRange(body.position.x, pos.x - 1e-4f, pos.x + 1e-4f, "body x == root x");
            Check.InRange(body.position.y, pos.y - 1e-4f, pos.y + 1e-4f, "body y == root y");
            Check.InRange(body.position.z, pos.z - 1e-4f, pos.z + 1e-4f, "body z == root z");
            Check.InRange(body.rotation.eulerY, 55f - 0.01f, 55f + 0.01f, "facing = root yaw 40 + yaw offset 15");

            // body follows the root: moving the root moves the body (same world position when local 0)
            custom.transform.position = new Vector3(9f, 0f, 4f);
            Check.InRange(body.position.x, 9f - 1e-4f, 9f + 1e-4f, "body follows the root x");
            Check.InRange(body.position.z, 4f - 1e-4f, 4f + 1e-4f, "body follows the root z");

            // preset path: same yaw rule
            GameObject presetRoot = new GameObject("Preset_Yaw");
            presetRoot.transform.position = pos;
            presetRoot.transform.rotation = Quaternion.Euler(0f, 40f, 0f);
            presetRoot.SetActive(false);
            NpcCharacterPresenter presetPresenter = presetRoot.AddComponent<NpcCharacterPresenter>();
            presetPresenter.Configure(NpcCharacterPreset.Darlene, 20f);
            presetRoot.SetActive(true);
            Transform presetBody = presetPresenter.Character.transform;
            Check.InRange(presetBody.position.x, pos.x - 1e-4f, pos.x + 1e-4f, "preset body x == root x");
            Check.InRange(presetBody.rotation.eulerY, 60f - 0.01f, 60f + 0.01f, "preset facing = root yaw 40 + offset 20");
            Check.True(ReferenceEquals(presetBody.parent, presetRoot.transform), "preset body parented to the root");
        }

        [Test]
        private void Presenter_CustomMode_ProceduralFallback_WhenNoModelIsRegistered()
        {
            Reset();
            // no Resources models at all: custom mode still works through the procedural fallback
            NpcCharacterPresenter presenter = SpawnCustom("Recruit_June", CharacterArchetype.Customer, 25, "June", 1.64f, new Vector3(1f, 0f, 1f));
            ProceduralCharacter pc = presenter.Character;
            Check.NotNull(pc, "character built even without a model");
            Check.False(pc.UsesModel, "falls back to the procedural mesh");
            Check.Equal("CustomerB", pc.ModelKey, "ModelKey still reports the key the recipe maps to");
            Check.Equal("June", pc.DisplayName, "custom name");
            Check.Equal("Character_Customer_June", pc.gameObject.name, "body root name");
            Check.Equal(1, NameplateAttacher.Calls.Count, "one nameplate attach");
            Check.Equal("Character_Customer_June|June|HeadAnchor", NameplateAttacher.Calls[0], "Attach args");
            Check.Equal("June", pc.gameObject.GetComponentInChildren<CharacterNameplate>(true).DisplayText, "nameplate June");
            Check.Equal(2, pc.Renderers.Length, "fallback body + head renderers");
            Check.NotNull(pc.gameObject.GetComponent<MeshFilter>().sharedMesh, "procedural body mesh on the child root");
            Check.Equal(null, pc.gameObject.GetComponent<CharacterWalkAnimator>(), "fallback has no walk animator");
            Check.InRange(pc.Height, 1.639f, 1.641f, "height 1.64");
            Check.InRange(pc.HeadAnchor.localPosition.y, 1.64f + 0.17f - 1e-3f, 1.64f + 0.17f + 1e-3f, "anchor 1.81");
        }

        [Test]
        private void Presenter_RecruitTable_MatchesNotebookPicks()
        {
            Reset();
            RegisterCustomers();
            // The five recruit picks documented in docs/notebooks/theo.md (For Mika — Leap 1):
            // name, seed, height, expected model key, palette label.
            string[] names = { "Mick", "June", "Tobias", "Lena", "Vivian" };
            int[] seeds = { 14, 25, 12, 5, 41 };
            float[] heights = { 1.78f, 1.64f, 1.92f, 1.66f, 1.68f };
            string[] keys = { "CustomerA", "CustomerB", "CustomerA", "CustomerB", "CustomerB" };
            string[] palettes = { "Sunday Best", "Hardware Clerk", "Oilfield Khaki", "Ranch Tan", "Dust Denim" };
            int[] paletteIndex = { 3, 5, 1, 6, 0 };

            for (int i = 0; i < names.Length; i++)
            {
                CharacterRecipe r = NpcCharacterPresenter.BuildCustomRecipe(CharacterArchetype.Customer, seeds[i], names[i], heights[i]);
                Check.Equal(names[i], r.DisplayName, "recruit " + names[i] + " display name");
                Check.Equal(CharacterArchetype.Customer, r.Archetype, "recruit " + names[i] + " archetype Customer");
                Check.Equal(keys[i], CharacterModelLibrary.ModelKeyFor(r), "recruit " + names[i] + " seed " + seeds[i] + " model key");
                Check.InRange(r.Height, heights[i] - 1e-3f, heights[i] + 1e-3f, "recruit " + names[i] + " height");
                Check.True(r.Palette.skin == CharacterPresets.CustomerPalettes[paletteIndex[i]].skin
                    && r.Palette.top == CharacterPresets.CustomerPalettes[paletteIndex[i]].top
                    && r.Palette.bottom == CharacterPresets.CustomerPalettes[paletteIndex[i]].bottom,
                    "recruit " + names[i] + " palette set = " + palettes[i]);
                Check.True(r.Validate().Count == 0, "recruit " + names[i] + " recipe validates");

                NpcCharacterPresenter p = SpawnCustom("Recruit_" + names[i], CharacterArchetype.Customer, seeds[i], names[i], heights[i]);
                Check.Equal(names[i], p.Character.DisplayName, "spawned recruit " + names[i] + " name");
                Check.Equal(keys[i], p.Character.ModelKey, "spawned recruit " + names[i] + " model");
                Check.Equal(names[i], p.Character.gameObject.GetComponentInChildren<CharacterNameplate>(true).DisplayText, "spawned recruit " + names[i] + " nameplate");
                Check.InRange(p.Character.Height, heights[i] - 1e-3f, heights[i] + 1e-3f, "spawned recruit " + names[i] + " height");
            }
            // 5 distinct palette sets (skin/top/bottom triples differ across the five recruits)
            for (int a = 0; a < paletteIndex.Length; a++)
            {
                for (int b = a + 1; b < paletteIndex.Length; b++)
                {
                    Check.False(paletteIndex[a] == paletteIndex[b], "recruits " + names[a] + " and " + names[b] + " use different palette sets");
                }
            }
        }

        [Test]
        private void Presenter_EnsureCharacter_BuildsOnInactiveRoot_WithoutAwake_AndIsIdempotent()
        {
            Reset();
            RegisterCustomers();
            // EditMode tests get no Awake from SetActive / AddComponent: they call the presenter's public
            // EnsureCharacter() directly. The stub's SetActive(true) models play-mode Awake, so both are checked.
            GameObject root = new GameObject("EditModeStyle");
            root.SetActive(false);
            NpcCharacterPresenter presenter = root.AddComponent<NpcCharacterPresenter>();
            presenter.ConfigureCustom(CharacterArchetype.Customer, 14, "Mick", 1.78f);
            Check.Equal(null, presenter.Character, "inactive root: Awake has not run yet");
            Check.Equal(0, NameplateAttacher.Calls.Count, "nothing attached before the build");

            ProceduralCharacter pc = presenter.EnsureCharacter();
            Check.NotNull(pc, "EnsureCharacter builds directly (the call Awake makes in play mode)");
            Check.True(ReferenceEquals(pc, presenter.Character), "presenter.Character exposes the built character");
            Check.True(ReferenceEquals(pc, presenter.EnsureCharacter()), "EnsureCharacter is idempotent (same character)");
            Check.Equal("Mick", pc.DisplayName, "custom name built on the inactive root");
            Check.Equal("Character_Customer_Mick", pc.gameObject.name, "body root name");
            Check.True(pc.UsesModel, "model path");
            Check.Equal("CustomerA", pc.ModelKey, "seed 14 -> CustomerA");
            Check.Equal(6, pc.Renderers.Length, "6 renderers");
            Check.InRange(pc.Height, 1.779f, 1.781f, "height 1.78");
            Check.Equal("Mick", pc.gameObject.GetComponentInChildren<CharacterNameplate>(true).DisplayText, "nameplate Mick");
            Check.Equal(1, NameplateAttacher.Calls.Count, "one nameplate attach");
            Check.True(ReferenceEquals(pc.transform.parent, root.transform), "body parented to the inactive root");
            Check.Equal(1, CountCharacterChildren(root), "one child character");

            // raising the root afterwards (play-mode Awake in the stub) reuses the built character
            root.SetActive(true);
            Check.True(ReferenceEquals(pc, presenter.Character), "Awake after EnsureCharacter reuses the built character");
            Check.Equal(1, NameplateAttacher.Calls.Count, "no second nameplate after Awake");
            Check.Equal(1, CountCharacterChildren(root), "no second child body after Awake");
        }

        // ---------------------------------------------------------------------------------------------
        //  preset mode regression + Configure interactions
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void Presenter_PresetMode_IsUnchanged_AndConfigureSwitchesBack()
        {
            Reset();
            Register("Darlene", MakeModel("Darlene", true, false));
            Register("Randy", MakeModel("Randy", false, false));
            Register("Shopkeeper", MakeModel("Shopkeeper", false, false));
            Register("Botanist", MakeModel("Botanist", true, true));

            // default presenter: preset Darlene, exactly as before
            GameObject root = new GameObject("Npc_Darlene");
            root.SetActive(false);
            NpcCharacterPresenter presenter = root.AddComponent<NpcCharacterPresenter>();
            Check.False(presenter.UseCustomRecipe, "custom mode off by default");
            Check.Equal(NpcCharacterPreset.Darlene, presenter.Preset, "default preset Darlene");
            Check.Equal(null, presenter.Character, "no character before Awake");
            root.SetActive(true);
            ProceduralCharacter pc = presenter.Character;
            Check.NotNull(pc, "preset character built");
            Check.Equal("Character_Darlene_Darlene", pc.gameObject.name, "preset root name unchanged");
            Check.Equal("Darlene", pc.DisplayName, "preset name");
            Check.True(pc.Recipe.SameAs(CharacterPresets.Darlene()), "preset recipe unchanged");
            Check.Equal("Darlene", pc.gameObject.GetComponentInChildren<CharacterNameplate>(true).DisplayText, "preset nameplate");
            Check.Equal(1, NameplateAttacher.Calls.Count, "one nameplate attach on the preset path");
            Check.Equal(4, pc.Renderers.Length, "Darlene model 4 renderers");

            // Configure(preset) selects the preset path
            Check.Equal("Randy", CharacterAssembler.SpawnRandy(null, Vector3.zero, 0f).name.Replace("Character_Randy_", ""), "sanity: SpawnRandy name");
            GameObject r2 = new GameObject("Npc_Randy");
            r2.SetActive(false);
            NpcCharacterPresenter p2 = r2.AddComponent<NpcCharacterPresenter>();
            p2.Configure(NpcCharacterPreset.Randy, 10f);
            Check.False(p2.UseCustomRecipe, "Configure(preset) is preset mode");
            r2.SetActive(true);
            Check.Equal("Character_Randy_Randy", p2.Character.gameObject.name, "Configure(Randy) builds Randy");
            Check.Equal("Randy", p2.Character.DisplayName, "Randy name");

            // ConfigureCustom then Configure(preset): the preset wins, custom fields are ignored
            GameObject r3 = new GameObject("Npc_Switch");
            r3.SetActive(false);
            NpcCharacterPresenter p3 = r3.AddComponent<NpcCharacterPresenter>();
            p3.ConfigureCustom(CharacterArchetype.Customer, 14, "Mick", 1.78f);
            Check.True(p3.UseCustomRecipe, "custom mode after ConfigureCustom");
            p3.Configure(NpcCharacterPreset.Shopkeeper);
            Check.False(p3.UseCustomRecipe, "Configure(preset) switches back to preset mode");
            r3.SetActive(true);
            Check.Equal("Character_Shopkeeper_Shopkeeper", p3.Character.gameObject.name, "preset Shopkeeper wins after Configure");
            Check.Equal("Shopkeeper", p3.Character.DisplayName, "Shopkeeper name");
            Check.Equal(2, p3.Character.Renderers.Length, "Shopkeeper 2 renderers");

            // Botanist preset still works through the presenter
            GameObject r4 = new GameObject("Npc_Rosa");
            r4.SetActive(false);
            NpcCharacterPresenter p4 = r4.AddComponent<NpcCharacterPresenter>();
            p4.Configure(NpcCharacterPreset.Botanist);
            r4.SetActive(true);
            Check.Equal("Character_Botanist_Rosa", p4.Character.gameObject.name, "Botanist preset through the presenter");
            Check.Equal("Rosa", p4.Character.GetComponentInChildren<CharacterNameplate>(true).DisplayText, "Rosa nameplate");

            // static helpers unchanged
            Check.Equal("Darlene", NpcCharacterPresenter.DisplayNameFor(NpcCharacterPreset.Darlene), "DisplayNameFor Darlene");
            Check.Equal("Randy", NpcCharacterPresenter.DisplayNameFor(NpcCharacterPreset.Randy), "DisplayNameFor Randy");
            Check.Equal("Shopkeeper", NpcCharacterPresenter.DisplayNameFor(NpcCharacterPreset.Shopkeeper), "DisplayNameFor Shopkeeper");
            Check.Equal("Rosa", NpcCharacterPresenter.DisplayNameFor(NpcCharacterPreset.Botanist), "DisplayNameFor Botanist");
            for (int i = 0; i < 4; i++)
            {
                NpcCharacterPreset which = (NpcCharacterPreset)i;
                CharacterRecipe r = NpcCharacterPresenter.RecipeFor(which);
                Check.NotNull(r, "RecipeFor " + which);
                Check.Equal(0, r.Validate().Count, "RecipeFor " + which + " validates");
            }
        }

        // ---------------------------------------------------------------------------------------------
        //  on-root ProceduralCharacter path (prefab with the component already on the root)
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void Presenter_OnRootProceduralCharacter_CustomRecipeApplied_InEitherAwakeOrder()
        {
            Reset();
            RegisterCustomers();

            // Order A: ProceduralCharacter added first -> its Awake builds the inspector default (Customer seed 0),
            // then the presenter's Awake rebuilds it with the custom recipe (same object, one nameplate, text Mick).
            GameObject a = new GameObject("NpcRoot_A");
            a.SetActive(false);
            ProceduralCharacter pcA = a.AddComponent<ProceduralCharacter>();
            NpcCharacterPresenter presenterA = a.AddComponent<NpcCharacterPresenter>();
            presenterA.ConfigureCustom(CharacterArchetype.Customer, 14, "Mick", 1.78f);
            a.SetActive(true);
            Check.True(ReferenceEquals(presenterA.Character, pcA), "presenter exposes the on-root ProceduralCharacter");
            Check.Equal(0, CountCharacterChildren(a), "no child character spawned when the root already carries ProceduralCharacter");
            Check.Equal("Mick", pcA.DisplayName, "custom name wins over the root's default build");
            Check.Equal("CustomerA", pcA.ModelKey, "custom seed 14 -> CustomerA on the root");
            Check.Equal(14, pcA.Recipe.Seed, "root recipe carries the custom seed");
            Check.Equal("Mick", pcA.gameObject.GetComponentInChildren<CharacterNameplate>(true).DisplayText, "single nameplate relabelled to Mick");
            Check.Equal(1, CountNameplates(a), "still exactly one nameplate");
            Check.Equal(1, NameplateAttacher.Calls.Count, "Attach called once (the rebuild only SetText)");
            Check.InRange(pcA.Height, 1.779f, 1.781f, "root height overridden to 1.78");

            // Order B: presenter added first -> its Awake initialises the not-yet-built root ProceduralCharacter
            // with the custom recipe; the ProceduralCharacter's own Awake then sees IsBuilt and returns.
            Reset();
            RegisterCustomers();
            GameObject b = new GameObject("NpcRoot_B");
            b.SetActive(false);
            NpcCharacterPresenter presenterB = b.AddComponent<NpcCharacterPresenter>();
            presenterB.ConfigureCustom(CharacterArchetype.Customer, 25, "June", 1.64f);
            ProceduralCharacter pcB = b.AddComponent<ProceduralCharacter>();
            b.SetActive(true);
            Check.True(ReferenceEquals(presenterB.Character, pcB), "presenter exposes the on-root ProceduralCharacter (order B)");
            Check.Equal(0, CountCharacterChildren(b), "no child character spawned (order B)");
            Check.True(pcB.IsBuilt, "root character built");
            Check.Equal("June", pcB.DisplayName, "custom name (order B)");
            Check.Equal("CustomerB", pcB.ModelKey, "seed 25 -> CustomerB (order B)");
            Check.Equal(25, pcB.Recipe.Seed, "custom seed on the root (order B)");
            Check.Equal("June", b.GetComponentInChildren<CharacterNameplate>(true).DisplayText, "nameplate June (order B)");
            Check.Equal(1, NameplateAttacher.Calls.Count, "one Attach call (order B)");

            // Preset mode on a root that already built its own character: legacy behaviour (expose, do not rebuild)
            Reset();
            Register("Darlene", MakeModel("Darlene", true, false));
            GameObject c = new GameObject("NpcRoot_C");
            c.SetActive(false);
            ProceduralCharacter pcC = c.AddComponent<ProceduralCharacter>();
            NpcCharacterPresenter presenterC = c.AddComponent<NpcCharacterPresenter>();
            presenterC.Configure(NpcCharacterPreset.Darlene);
            c.SetActive(true);
            Check.True(ReferenceEquals(presenterC.Character, pcC), "preset mode exposes the root character");
            Check.Equal(CharacterRecipeGenerator.ForArchetype(CharacterArchetype.Customer, 0).DisplayName, pcC.DisplayName, "preset mode leaves the root's own build untouched");
            Check.Equal(0, CountCharacterChildren(c), "preset mode does not spawn a child on a root with ProceduralCharacter");
        }
    }
}
