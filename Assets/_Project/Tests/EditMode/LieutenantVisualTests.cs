using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Underlord.Gameplay;
using Underlord.Gameplay.Characters;
using Underlord.Gameplay.Characters.Nameplates;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// Leap 2 (L6 "The Machine") EditMode checks for the 26 lieutenant looks:
    /// Assets/_Project/Resources/Characters/lieutenants.json + LieutenantVisualLibrary (real Resources
    /// load + real JsonUtility) + NpcCharacterPresenter custom-recipe mode spawning the real
    /// CustomerA/CustomerB models (6 renderers, 4-limb walk animator, nameplate = the Core name passed
    /// to Apply).
    ///
    /// CANONICAL COPY: Assets/_Project/Tests/EditMode/LieutenantVisualTests.cs; byte-identical mirror at
    /// Tools/CharacterVerifier/UnityEditMode/LieutenantVisualTests.cs (keep in sync with `cmp`).
    /// CharacterVerifier does not compile this file (NUnit / Unity Resources).
    /// Nothing here creates materials or modifies assets: spawned roots are destroyed in TearDown.
    ///
    /// EditMode note: SetActive(true) does NOT run MonoBehaviour.Awake outside play mode, so the tests
    /// build through NpcCharacterPresenter.EnsureCharacter() — the public hook Awake calls in play mode.
    /// In play mode Awake calls EnsureCharacter() on activation; in EditMode the test calls it explicitly.
    /// </summary>
    [TestFixture]
    public class LieutenantVisualTests
    {
        private static readonly string[] Archetypes = { "bookkeeper", "enforcer", "connector", "chemist", "driver", "muscle" };
        private static readonly int[] ForbiddenSeeds = { 0, 5, 12, 14, 25, 41 }; // presets (0) + Leap 1 recruits

        private readonly List<GameObject> _spawned = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            LieutenantVisualLibrary.ResetCache();
            _spawned.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = _spawned.Count - 1; i >= 0; i--)
            {
                if (_spawned[i] != null) UnityEngine.Object.DestroyImmediate(_spawned[i]);
            }
            _spawned.Clear();
            LieutenantVisualLibrary.ResetCache();
        }

        private static string IdFor(int index)
        {
            return "lt_" + (index + 1).ToString("00", System.Globalization.CultureInfo.InvariantCulture);
        }

        private static int PaletteIndex(CharacterRecipe recipe)
        {
            for (int p = 0; p < CharacterPresets.CustomerPalettes.Length; p++)
            {
                CharacterPalette pal = CharacterPresets.CustomerPalettes[p];
                if (pal.skin == recipe.Palette.skin && pal.top == recipe.Palette.top && pal.bottom == recipe.Palette.bottom && pal.hair == recipe.Palette.hair) return p;
            }
            return -1;
        }

        // ---------------------------------------------------------------------------------------------
        //  JSON asset + library
        // ---------------------------------------------------------------------------------------------

        [Test]
        public void LieutenantJson_AssetLoads_AndMatchesArchetypeRoundRobin()
        {
            TextAsset asset = Resources.Load<TextAsset>("Characters/lieutenants");
            Assert.IsNotNull(asset, "Resources.Load<TextAsset>('Characters/lieutenants') — lieutenants.json must sit in Assets/_Project/Resources/Characters/");
            Assert.IsTrue(asset.text.Contains("\"lt_26\""), "the JSON lists lt_01..lt_26");
            Assert.IsTrue(asset.text.Contains("\"bookkeeper\"") && asset.text.Contains("\"muscle\""), "the JSON carries Core archetype labels");
        }

        [Test]
        public void LieutenantLibrary_Loads26Looks_IdsRoundRobinSeedsHeights()
        {
            LieutenantVisualLibrary.ResetCache();
            Assert.AreEqual(26, LieutenantVisualLibrary.Count, "Count == 26");
            Assert.IsTrue(LieutenantVisualLibrary.LoadedFromJson, "loaded from Resources/Characters/lieutenants.json (JsonUtility)");
            Assert.AreEqual(26, LieutenantVisualLibrary.ExpectedCount, "ExpectedCount 26");
            Assert.AreEqual(6, LieutenantVisualLibrary.Archetypes.Length, "6 archetype labels");
            for (int a = 0; a < 6; a++) Assert.AreEqual(Archetypes[a], LieutenantVisualLibrary.Archetypes[a], "Archetypes[" + a + "]");

            HashSet<int> seeds = new HashSet<int>();
            int even = 0, odd = 0;
            for (int i = 0; i < 26; i++)
            {
                LieutenantLook look;
                Assert.IsTrue(LieutenantVisualLibrary.TryGet(i, out look), "TryGet(" + i + ")");
                Assert.AreEqual(i, look.Index, "look.Index at " + i);
                Assert.AreEqual(IdFor(i), look.Id, "id at index " + i + " (lt_01 -> 0)");
                Assert.AreEqual(Archetypes[i % 6], look.Archetype, "Core round-robin archetype at index " + i + " (" + look.Id + ")");
                Assert.AreEqual(look.Id, LieutenantVisualLibrary.IdFor(i), "IdFor(" + i + ")");
                Assert.AreEqual(i, LieutenantVisualLibrary.IndexOfId(look.Id), "IndexOfId(" + look.Id + ")");
                Assert.AreEqual(look.Archetype, LieutenantVisualLibrary.ArchetypeFor(i), "ArchetypeFor(" + i + ")");
                Assert.AreEqual(look.Seed, LieutenantVisualLibrary.SeedFor(i), "SeedFor(" + i + ")");
                Assert.AreEqual(look.Height, LieutenantVisualLibrary.HeightFor(i), "HeightFor(" + i + ")");
                Assert.That(look.Seed, Is.GreaterThan(0), "seed positive at " + look.Id);
                Assert.IsTrue(seeds.Add(look.Seed), "seed distinct at " + look.Id + " (seed " + look.Seed + ")");
                Assert.IsTrue(Array.IndexOf(ForbiddenSeeds, look.Seed) < 0, "seed " + look.Seed + " at " + look.Id + " avoids preset 0 and the recruit seeds 5/12/14/25/41");
                Assert.That(look.Height, Is.InRange(1.58f, 1.94f), "height of " + look.Id + " inside 1.58-1.94 m");
                Assert.AreEqual(0f, look.YawOffset, "yawOffset 0 at " + look.Id);
                Assert.AreEqual((look.Seed & 1) == 0 ? "CustomerA" : "CustomerB", look.ModelKey, "ModelKey = seed parity at " + look.Id);
                if ((look.Seed & 1) == 0) even++; else odd++;

                LieutenantLook byId;
                Assert.IsTrue(LieutenantVisualLibrary.TryGetById(look.Id, out byId), "TryGetById(" + look.Id + ")");
                Assert.AreEqual(look.Seed, byId.Seed, "TryGetById seed " + look.Id);
                Assert.AreEqual(look.Height, byId.Height, "TryGetById height " + look.Id);
                Assert.AreEqual(i, byId.Index, "TryGetById index " + look.Id);
            }
            Assert.AreEqual(13, even, "13 even seeds (CustomerA model)");
            Assert.AreEqual(13, odd, "13 odd seeds (CustomerB model)");

            LieutenantLook none;
            Assert.IsFalse(LieutenantVisualLibrary.TryGet(-1, out none), "TryGet(-1) false");
            Assert.IsFalse(LieutenantVisualLibrary.TryGet(26, out none), "TryGet(26) false");
            Assert.IsFalse(LieutenantVisualLibrary.TryGetById("lt_00", out none), "TryGetById(lt_00) false");
            Assert.IsFalse(LieutenantVisualLibrary.TryGetById("lt_27", out none), "TryGetById(lt_27) false");
            Assert.IsFalse(LieutenantVisualLibrary.TryGetById(null, out none), "TryGetById(null) false");
            Assert.AreEqual(-1, LieutenantVisualLibrary.IndexOfId("lt_99"), "IndexOfId unknown -1");

            // per-archetype height bands (docs/art/characters/lieutenants.md) and within-archetype variation
            float[] bandMin = { 1.60f, 1.80f, 1.70f, 1.64f, 1.70f, 1.84f };
            float[] bandMax = { 1.74f, 1.92f, 1.82f, 1.76f, 1.84f, 1.94f };
            List<float>[] heights = new List<float>[6];
            for (int a = 0; a < 6; a++) heights[a] = new List<float>();
            for (int i = 0; i < 26; i++)
            {
                LieutenantLook look;
                LieutenantVisualLibrary.TryGet(i, out look);
                int slot = i % 6;
                Assert.That(look.Height, Is.InRange(bandMin[slot], bandMax[slot]), look.Id + " (" + look.Archetype + ") height inside its archetype band");
                if (!heights[slot].Contains(look.Height)) heights[slot].Add(look.Height);
            }
            for (int a = 0; a < 6; a++) Assert.GreaterOrEqual(heights[a].Count, 2, "archetype " + Archetypes[a] + " has varied heights");

            // reset cache reloads the same table
            LieutenantVisualLibrary.ResetCache();
            Assert.AreEqual(26, LieutenantVisualLibrary.Count, "Count 26 after ResetCache");
            Assert.IsTrue(LieutenantVisualLibrary.LoadedFromJson, "still loaded from JSON after reload");
        }

        // ---------------------------------------------------------------------------------------------
        //  Apply -> presenter custom-recipe mode -> real model
        // ---------------------------------------------------------------------------------------------

        [Test]
        public void LieutenantLibrary_Apply_MapsEveryLookToPresenter_AndSpawns26DistinctCharacters()
        {
            HashSet<string> signatures = new HashSet<string>();
            HashSet<int> seeds = new HashSet<int>();
            HashSet<int> allPalettes = new HashSet<int>();
            HashSet<string> heights = new HashSet<string>();
            int[] paletteIndex = new int[26];
            string[] modelAndPalette = new string[26];
            string[] fullAdjacent = new string[26];
            int even = 0, odd = 0;

            for (int i = 0; i < 26; i++)
            {
                LieutenantLook look;
                Assert.IsTrue(LieutenantVisualLibrary.TryGet(i, out look), "TryGet(" + i + ")");
                string displayName = "Lieutenant " + IdFor(i);

                GameObject root = new GameObject("LtRoot_" + look.Id);
                root.transform.position = new Vector3(i * 2f, 0f, 0f);
                root.SetActive(false);
                _spawned.Add(root);
                NpcCharacterPresenter presenter = root.AddComponent<NpcCharacterPresenter>();
                Assert.IsFalse(presenter.UseCustomRecipe, look.Id + ": presenter starts in preset mode");
                Assert.IsTrue(LieutenantVisualLibrary.Apply(presenter, i, displayName), look.Id + ": Apply returns true");

                // Apply only configures the presenter (custom-recipe mode, archetype Customer, seed/name/height/yaw)
                Assert.IsTrue(presenter.UseCustomRecipe, look.Id + ": custom-recipe mode on");
                Assert.AreEqual(CharacterArchetype.Customer, presenter.CustomArchetype, look.Id + ": civilian Customer archetype");
                Assert.AreEqual(look.Seed, presenter.CustomSeed, look.Id + ": customSeed");
                Assert.AreEqual(displayName, presenter.CustomDisplayName, look.Id + ": customDisplayName = Core name");
                Assert.AreEqual(look.Height, presenter.CustomHeight, look.Id + ": customHeight");
                Assert.AreEqual(look.YawOffset, presenter.YawOffsetDegrees, look.Id + ": yawOffset");
                Assert.IsNull(presenter.Character, look.Id + ": nothing built before activation");

                CharacterRecipe recipe = presenter.BuildRecipe();
                Assert.AreEqual(displayName, recipe.DisplayName, look.Id + ": recipe DisplayName");
                Assert.AreEqual(CharacterArchetype.Customer, recipe.Archetype, look.Id + ": recipe archetype");
                Assert.AreEqual(look.Seed, recipe.Seed, look.Id + ": recipe seed");
                Assert.That(recipe.Height, Is.EqualTo(look.Height).Within(1e-3f), look.Id + ": recipe height");
                Assert.AreEqual(0, recipe.Validate().Count, look.Id + ": recipe validates");
                Assert.AreEqual(look.ModelKey, CharacterModelLibrary.ModelKeyFor(recipe), look.Id + ": model key = seed parity");

                // build the real model through the presenter's public hook (Awake -> EnsureCharacter in play mode;
                // EditMode does not run Awake on SetActive, so the test calls it explicitly): 6 renderers,
                // 4-limb walk animator, nameplate = Core name
                root.SetActive(true);
                ProceduralCharacter pc = presenter.EnsureCharacter();
                Assert.IsNotNull(pc, look.Id + ": character built via presenter.EnsureCharacter()");
                Assert.AreSame(pc, presenter.Character, look.Id + ": presenter.Character exposes the built character");
                Assert.AreSame(pc, presenter.EnsureCharacter(), look.Id + ": EnsureCharacter is idempotent (same character again)");
                Assert.AreEqual(displayName, pc.DisplayName, look.Id + ": DisplayName");
                Assert.AreEqual("Character_Customer_" + displayName, pc.gameObject.name, look.Id + ": body root name");
                Assert.IsTrue(pc.UsesModel, look.Id + ": model path (Resources/Characters/" + look.ModelKey + ")");
                Assert.AreEqual(look.ModelKey, pc.ModelKey, look.Id + ": ModelKey = seed parity");
                if ((look.Seed & 1) == 0) even++; else odd++;
                Assert.AreEqual(6, pc.Renderers.Length, look.Id + ": 6 renderers (body + head + LegL + LegR + ArmL + ArmR)");
                CharacterWalkAnimator walk = pc.gameObject.GetComponent<CharacterWalkAnimator>();
                Assert.IsNotNull(walk, look.Id + ": CharacterWalkAnimator on the limbed customer model");
                Assert.AreEqual(4, walk.LimbCount, look.Id + ": 4 limbs");
                Assert.AreEqual("LegL,LegR,ArmL,ArmR", walk.LimbNames, look.Id + ": LimbNames");
                Assert.That(pc.Height, Is.EqualTo(look.Height).Within(1e-3f), look.Id + ": character height " + look.Height);
                Assert.That(pc.gameObject.GetComponent<CapsuleCollider>().height, Is.EqualTo(look.Height).Within(1e-3f), look.Id + ": collider height");
                Assert.That(pc.HeadAnchor.localPosition.y, Is.EqualTo(look.Height + 0.17f).Within(1e-3f), look.Id + ": HeadAnchor at height + 0.17");
                Transform model = pc.gameObject.transform.Find("Model");
                Assert.IsNotNull(model, look.Id + ": Model child");
                float expectedScale = pc.Recipe.Height / CharacterModelLibrary.DefaultHeight(look.ModelKey);
                Assert.That(model.localScale.x, Is.EqualTo(expectedScale).Within(1e-3f), look.Id + ": model scaled to the lieutenant height");

                CharacterNameplate[] plates = pc.gameObject.GetComponentsInChildren<CharacterNameplate>(true);
                Assert.AreEqual(1, plates.Length, look.Id + ": exactly one nameplate");
                Assert.AreEqual(displayName, plates[0].DisplayText, look.Id + ": nameplate text = the Core name passed to Apply");
                Assert.AreSame(pc.HeadAnchor, plates[0].HeadAnchor, look.Id + ": nameplate bound to HeadAnchor");

                // distinctness
                string sig = pc.ModelKey + "|" + recipe.Palette.skin + "|" + recipe.Palette.top + "|" + recipe.Palette.bottom + "|" + recipe.Build + "|" + recipe.Hat + "|"
                    + recipe.Hair + "|" + recipe.Top + "|" + recipe.Shoes + "|" + recipe.Accessory + "|" + recipe.FacialHair;
                Assert.IsTrue(signatures.Add(sig), look.Id + ": look signature unique (" + sig + ")");
                Assert.IsTrue(seeds.Add(look.Seed), look.Id + ": seed unique");
                heights.Add(look.Height.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
                int pal = PaletteIndex(recipe);
                Assert.GreaterOrEqual(pal, 0, look.Id + ": maps to one of the 9 customer palette sets");
                paletteIndex[i] = pal;
                allPalettes.Add(pal);
                modelAndPalette[i] = look.ModelKey + "|" + pal;
                fullAdjacent[i] = modelAndPalette[i] + "|" + look.Height.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
            }

            Assert.AreEqual(26, signatures.Count, "26 distinct look signatures");
            Assert.AreEqual(26, seeds.Count, "26 distinct seeds");
            Assert.AreEqual(13, even, "13 lieutenants on the CustomerA model");
            Assert.AreEqual(13, odd, "13 lieutenants on the CustomerB model");
            Assert.AreEqual(9, allPalettes.Count, "all 9 customer palette sets appear");
            Assert.GreaterOrEqual(heights.Count, 10, "heights varied across the roster (" + heights.Count + " distinct)");
            for (int i = 1; i < 26; i++)
            {
                Assert.AreNotEqual(modelAndPalette[i - 1], modelAndPalette[i], "adjacent lieutenants " + IdFor(i - 1) + " and " + IdFor(i) + " differ in model+palette");
                Assert.AreNotEqual(fullAdjacent[i - 1], fullAdjacent[i], "adjacent lieutenants " + IdFor(i - 1) + " and " + IdFor(i) + " differ in model+palette+height");
            }
            for (int block = 0; block < 4; block++)
            {
                HashSet<int> pals = new HashSet<int>();
                for (int k = 0; k < 6; k++) pals.Add(paletteIndex[block * 6 + k]);
                Assert.AreEqual(6, pals.Count, "block " + (block + 1) + " (" + IdFor(block * 6) + ".." + IdFor(block * 6 + 5) + ") uses 6 distinct palette sets");
            }
        }

        [Test]
        public void LieutenantLibrary_Apply_BlankNameKeepsGenerated_AndInvalidArgsReturnFalse()
        {
            LieutenantVisualLibrary.ResetCache();

            // blank / null name -> the generated customer name stays (and lands on the nameplate)
            GameObject root = new GameObject("LtRoot_blank");
            root.SetActive(false);
            _spawned.Add(root);
            NpcCharacterPresenter presenter = root.AddComponent<NpcCharacterPresenter>();
            Assert.IsTrue(LieutenantVisualLibrary.Apply(presenter, 6, "   "), "Apply(6, blank) true");
            LieutenantLook look6;
            LieutenantVisualLibrary.TryGet(6, out look6);
            Assert.AreEqual("lt_07", look6.Id, "index 6 = lt_07");
            Assert.AreEqual(look6.Seed, presenter.CustomSeed, "lt_07 seed applied");
            string generated = CharacterRecipeGenerator.Customer(look6.Seed).DisplayName;
            Assert.AreEqual(generated, presenter.BuildRecipe().DisplayName, "blank Core name keeps the generated customer name");
            root.SetActive(true);
            ProceduralCharacter pc = presenter.EnsureCharacter();
            Assert.IsNotNull(pc, "blank-name character built via presenter.EnsureCharacter()");
            Assert.AreSame(pc, presenter.Character, "presenter.Character exposes the built character");
            Assert.AreEqual(generated, pc.DisplayName, "blank name -> generated name on the character");
            Assert.AreEqual(generated, pc.gameObject.GetComponentInChildren<CharacterNameplate>(true).DisplayText, "blank name -> generated nameplate");
            Assert.AreEqual(6, pc.Renderers.Length, "lt_07 spawned on the model path");

            // ApplyById by Core id
            GameObject byIdRoot = new GameObject("LtRoot_byId");
            byIdRoot.SetActive(false);
            _spawned.Add(byIdRoot);
            NpcCharacterPresenter byId = byIdRoot.AddComponent<NpcCharacterPresenter>();
            Assert.IsTrue(LieutenantVisualLibrary.ApplyById(byId, "lt_12", "Vex"), "ApplyById(lt_12) true");
            Assert.AreEqual(LieutenantVisualLibrary.SeedFor(11), byId.CustomSeed, "ApplyById uses the lt_12 row (index 11)");
            Assert.AreEqual(LieutenantVisualLibrary.HeightFor(11), byId.CustomHeight, "ApplyById height");
            Assert.AreEqual("Vex", byId.CustomDisplayName, "ApplyById name");

            // invalid arguments: false, presenter left in preset mode
            GameObject badRoot = new GameObject("LtRoot_bad");
            badRoot.SetActive(false);
            _spawned.Add(badRoot);
            NpcCharacterPresenter bad = badRoot.AddComponent<NpcCharacterPresenter>();
            Assert.IsFalse(LieutenantVisualLibrary.Apply(null, 0, "x"), "Apply(null presenter) false");
            Assert.IsFalse(LieutenantVisualLibrary.Apply(bad, -1, "x"), "Apply(-1) false");
            Assert.IsFalse(LieutenantVisualLibrary.Apply(bad, 26, "x"), "Apply(26) false");
            Assert.IsFalse(LieutenantVisualLibrary.Apply(bad, 999, "x"), "Apply(999) false");
            Assert.IsFalse(LieutenantVisualLibrary.ApplyById(null, "lt_01", "x"), "ApplyById(null presenter) false");
            Assert.IsFalse(LieutenantVisualLibrary.ApplyById(bad, "lt_99", "x"), "ApplyById(unknown id) false");
            Assert.IsFalse(LieutenantVisualLibrary.ApplyById(bad, null, "x"), "ApplyById(null id) false");
            Assert.IsFalse(bad.UseCustomRecipe, "failed Apply leaves the presenter in preset mode");
            Assert.AreEqual(0, bad.CustomSeed, "failed Apply leaves customSeed untouched");
            Assert.IsNull(bad.Character, "failed Apply builds nothing");
        }
    }
}
