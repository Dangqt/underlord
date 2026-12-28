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
    /// L8 "Nemesis" (Leap 2) EditMode checks for the 6 rival-boss looks:
    /// Assets/_Project/Resources/Characters/nemeses.json + NemesisVisualLibrary (real Resources load +
    /// real JsonUtility) + NpcCharacterPresenter custom-recipe mode spawning the real CustomerA /
    /// CustomerB models (6 renderers, 4-limb walk animator, nameplate = the Core boss name passed in).
    ///
    /// CANONICAL COPY: Assets/_Project/Tests/EditMode/NemesisVisualTests.cs; byte-identical mirror at
    /// Tools/CharacterVerifier/UnityEditMode/NemesisVisualTests.cs (keep in sync with `cmp`).
    /// CharacterVerifier does not compile this file (NUnit / Unity Resources).
    /// Nothing here creates materials or modifies assets: spawned roots are destroyed in TearDown.
    ///
    /// EditMode note: SetActive(true) does NOT run MonoBehaviour.Awake outside play mode, so the tests
    /// build through NpcCharacterPresenter.EnsureCharacter() — the public hook Awake calls in play mode.
    /// In play mode Awake calls EnsureCharacter() on activation; in EditMode the test calls it explicitly.
    /// </summary>
    [TestFixture]
    public class NemesisVisualTests
    {
        // Core order is 1:1 with the index: nem_01 kingpin ... nem_06 heiress.
        private static readonly string[] Archetypes = { "kingpin", "fixer", "butcher", "ghost", "warden", "heiress" };
        // design height bands (docs/art/characters/nemeses.md)
        private static readonly float[] BandMin = { 1.86f, 1.72f, 1.88f, 1.62f, 1.82f, 1.66f };
        private static readonly float[] BandMax = { 1.94f, 1.80f, 1.94f, 1.72f, 1.90f, 1.76f };
        private static readonly int[] ForbiddenSeeds = { 0, 5, 12, 14, 25, 41 }; // preset 0 + Leap 1 recruits

        private readonly List<GameObject> _spawned = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            NemesisVisualLibrary.ResetCache();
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
            NemesisVisualLibrary.ResetCache();
            LieutenantVisualLibrary.ResetCache();
        }

        private static string IdFor(int index)
        {
            return "nem_" + (index + 1).ToString("00", System.Globalization.CultureInfo.InvariantCulture);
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
        public void NemesisJson_AssetLoads_AndLibrariesAreIndependent()
        {
            TextAsset asset = Resources.Load<TextAsset>("Characters/nemeses");
            Assert.IsNotNull(asset, "Resources.Load<TextAsset>('Characters/nemeses') — nemeses.json must sit in Assets/_Project/Resources/Characters/");
            Assert.IsTrue(asset.text.Contains("\"nem_01\"") && asset.text.Contains("\"nem_06\""), "the JSON lists nem_01..nem_06");
            foreach (string archetype in Archetypes) Assert.IsTrue(asset.text.Contains("\"" + archetype + "\""), "the JSON carries the archetype label '" + archetype + "'");

            NemesisVisualLibrary.ResetCache();
            Assert.AreEqual(6, NemesisVisualLibrary.Count, "Count == 6");
            Assert.IsTrue(NemesisVisualLibrary.LoadedFromJson, "loaded from Resources/Characters/nemeses.json (JsonUtility)");

            // Independence: the two tables have separate static caches and separate Resources paths and
            // never call each other (LoadedFromJson is lazy — reading it loads that library's own JSON,
            // so independence is checked by loading both and seeing that neither overwrites the other).
            LieutenantVisualLibrary.ResetCache();
            Assert.AreEqual(26, LieutenantVisualLibrary.Count, "lieutenant roster loads independently (26)");
            Assert.IsTrue(LieutenantVisualLibrary.LoadedFromJson, "lieutenants.json loads from its own Resources asset");
            Assert.AreEqual(6, NemesisVisualLibrary.Count, "nemesis table still 6 after loading lieutenants");
            Assert.IsTrue(NemesisVisualLibrary.LoadedFromJson, "nemesis table still loaded from its own JSON");
            LieutenantLook nem0, lt0;
            Assert.IsTrue(NemesisVisualLibrary.TryGetById("nem_01", out nem0), "nem_01 still resolves after loading lieutenants");
            Assert.AreEqual("kingpin", nem0.Archetype, "nem_01 keeps its archetype (not overwritten by the lieutenant table)");
            Assert.AreEqual(6, NemesisVisualLibrary.IndexOfId("nem_06") + 1, "nemesis ids intact (nem_06 at index 5)");
            Assert.IsTrue(LieutenantVisualLibrary.TryGetById("lt_01", out lt0), "lt_01 resolves from the lieutenant table");
            Assert.AreEqual("bookkeeper", lt0.Archetype, "lt_01 keeps its archetype");
            Assert.IsFalse(NemesisVisualLibrary.TryGetById("lt_01", out nem0), "lieutenant ids are not nemesis ids");
            Assert.IsFalse(LieutenantVisualLibrary.TryGetById("nem_01", out lt0), "nemesis ids are not lieutenant ids");
            Assert.AreEqual(6, NemesisVisualLibrary.Count, "nemesis Count unchanged");
            Assert.AreEqual(26, LieutenantVisualLibrary.Count, "lieutenant Count unchanged");
        }

        [Test]
        public void NemesisLibrary_Exposes6Looks_IdsArchetypesSeedsHeightsPalettes()
        {
            NemesisVisualLibrary.ResetCache();
            LieutenantVisualLibrary.ResetCache();
            Assert.AreEqual(6, NemesisVisualLibrary.Count, "Count == 6");
            Assert.IsTrue(NemesisVisualLibrary.LoadedFromJson, "loaded from the JSON asset");
            Assert.AreEqual(6, NemesisVisualLibrary.ExpectedCount, "ExpectedCount 6");
            Assert.AreEqual(6, NemesisVisualLibrary.Archetypes.Length, "6 archetype labels");
            for (int a = 0; a < 6; a++) Assert.AreEqual(Archetypes[a], NemesisVisualLibrary.Archetypes[a], "Archetypes[" + a + "]");

            // lieutenant seeds (from the real lieutenants.json through the existing library) for the collision check
            HashSet<int> lieutenantSeeds = new HashSet<int>();
            Assert.AreEqual(26, LieutenantVisualLibrary.Count, "lieutenant roster loads (26)");
            for (int i = 0; i < 26; i++)
            {
                LieutenantLook lt;
                Assert.IsTrue(LieutenantVisualLibrary.TryGet(i, out lt), "lieutenant TryGet(" + i + ")");
                lieutenantSeeds.Add(lt.Seed);
            }
            Assert.AreEqual(26, lieutenantSeeds.Count, "26 distinct lieutenant seeds");

            HashSet<int> seeds = new HashSet<int>();
            HashSet<int> paletteSets = new HashSet<int>();
            HashSet<int> heights = new HashSet<int>();
            int even = 0, odd = 0;
            for (int i = 0; i < 6; i++)
            {
                LieutenantLook look;
                Assert.IsTrue(NemesisVisualLibrary.TryGet(i, out look), "TryGet(" + i + ")");
                Assert.AreEqual(i, look.Index, "look.Index at " + i);
                Assert.AreEqual(IdFor(i), look.Id, "id at index " + i + " (nem_01 -> 0)");
                Assert.AreEqual(Archetypes[i], look.Archetype, "Core archetype 1:1 at index " + i + " (" + look.Id + ")");
                Assert.AreEqual(look.Id, NemesisVisualLibrary.IdFor(i), "IdFor(" + i + ")");
                Assert.AreEqual(i, NemesisVisualLibrary.IndexOfId(look.Id), "IndexOfId(" + look.Id + ")");
                Assert.AreEqual(look.Archetype, NemesisVisualLibrary.ArchetypeFor(i), "ArchetypeFor(" + i + ")");
                Assert.AreEqual(look.Seed, NemesisVisualLibrary.SeedFor(i), "SeedFor(" + i + ")");
                Assert.AreEqual(look.Height, NemesisVisualLibrary.HeightFor(i), "HeightFor(" + i + ")");
                Assert.That(look.Seed, Is.GreaterThan(0), "seed positive at " + look.Id);
                Assert.IsTrue(seeds.Add(look.Seed), "seed distinct at " + look.Id + " (seed " + look.Seed + ")");
                Assert.IsTrue(Array.IndexOf(ForbiddenSeeds, look.Seed) < 0, "seed " + look.Seed + " at " + look.Id + " avoids preset 0 and the recruit seeds 5/12/14/25/41");
                Assert.IsFalse(lieutenantSeeds.Contains(look.Seed), "seed " + look.Seed + " at " + look.Id + " does not collide with a lieutenant seed");
                Assert.That(look.Height, Is.InRange(BandMin[i], BandMax[i]), "height of " + look.Id + " (" + look.Archetype + ") inside its band " + BandMin[i] + "-" + BandMax[i]);
                Assert.AreEqual(0f, look.YawOffset, "yawOffset 0 at " + look.Id);
                Assert.AreEqual((look.Seed & 1) == 0 ? "CustomerA" : "CustomerB", look.ModelKey, "ModelKey = seed parity at " + look.Id);
                if ((look.Seed & 1) == 0) even++; else odd++;
                heights.Add((int)Math.Round(look.Height * 100f));

                LieutenantLook byId;
                Assert.IsTrue(NemesisVisualLibrary.TryGetById(look.Id, out byId), "TryGetById(" + look.Id + ")");
                Assert.AreEqual(look.Seed, byId.Seed, "TryGetById seed " + look.Id);
                Assert.AreEqual(look.Height, byId.Height, "TryGetById height " + look.Id);
                Assert.AreEqual(i, byId.Index, "TryGetById index " + look.Id);

                // palette set label (shared LieutenantLook.PaletteLabel) matches the seeded Customer recipe
                int pal = PaletteIndex(CharacterRecipeGenerator.Customer(look.Seed));
                Assert.GreaterOrEqual(pal, 0, look.Id + ": seed maps to a customer palette set");
                Assert.AreEqual(CharacterPresets.CustomerPaletteLabels[pal], look.PaletteLabel, look.Id + ": PaletteLabel");
                paletteSets.Add(pal);
            }
            Assert.AreEqual(3, even, "3 even seeds (CustomerA model: kingpin, fixer, butcher... per JSON)");
            Assert.AreEqual(3, odd, "3 odd seeds (CustomerB model)");
            Assert.AreEqual(6, seeds.Count, "6 distinct seeds");
            Assert.AreEqual(6, paletteSets.Count, "6 different customer palette sets (one per boss)");
            Assert.AreEqual(6, heights.Count, "6 distinct boss heights");

            // documented picks: kingpin + butcher on CustomerA, ghost + heiress on CustomerB
            LieutenantLook kingpin, fixer, butcher, ghost, warden, heiress;
            NemesisVisualLibrary.TryGetById("nem_01", out kingpin);
            NemesisVisualLibrary.TryGetById("nem_02", out fixer);
            NemesisVisualLibrary.TryGetById("nem_03", out butcher);
            NemesisVisualLibrary.TryGetById("nem_04", out ghost);
            NemesisVisualLibrary.TryGetById("nem_05", out warden);
            NemesisVisualLibrary.TryGetById("nem_06", out heiress);
            Assert.AreEqual("CustomerA", kingpin.ModelKey, "kingpin on CustomerA");
            Assert.AreEqual("CustomerA", butcher.ModelKey, "butcher on CustomerA");
            Assert.AreEqual("CustomerB", ghost.ModelKey, "ghost on CustomerB");
            Assert.AreEqual("CustomerB", heiress.ModelKey, "heiress on CustomerB");
            Assert.AreEqual("CustomerB", fixer.ModelKey, "fixer on CustomerB");
            Assert.AreEqual("CustomerA", warden.ModelKey, "warden on CustomerA");

            LieutenantLook none;
            Assert.IsFalse(NemesisVisualLibrary.TryGet(-1, out none), "TryGet(-1) false");
            Assert.IsFalse(NemesisVisualLibrary.TryGet(6, out none), "TryGet(6) false");
            Assert.IsFalse(NemesisVisualLibrary.TryGetById("nem_00", out none), "TryGetById(nem_00) false");
            Assert.IsFalse(NemesisVisualLibrary.TryGetById("nem_07", out none), "TryGetById(nem_07) false");
            Assert.IsFalse(NemesisVisualLibrary.TryGetById("lt_01", out none), "TryGetById(lt_01) false");
            Assert.IsFalse(NemesisVisualLibrary.TryGetById(null, out none), "TryGetById(null) false");
            Assert.AreEqual(-1, NemesisVisualLibrary.IndexOfId("nem_99"), "IndexOfId unknown -1");
            Assert.AreEqual(Archetypes[2], NemesisVisualLibrary.ArchetypeFor(8), "ArchetypeFor out of range wraps the 6 archetypes (8 % 6 = 2)");

            // reset cache reloads the same table
            NemesisVisualLibrary.ResetCache();
            Assert.AreEqual(6, NemesisVisualLibrary.Count, "Count 6 after ResetCache");
            Assert.IsTrue(NemesisVisualLibrary.LoadedFromJson, "still loaded from JSON after reload");
        }

        // ---------------------------------------------------------------------------------------------
        //  Apply -> presenter custom-recipe mode -> real models
        // ---------------------------------------------------------------------------------------------

        [Test]
        public void NemesisLibrary_Apply_MapsEveryLook_AndSpawns6DistinctBossCharacters()
        {
            string[] bossNames = { "Don Vito", "The Fixer", "The Butcher", "Ghost", "The Warden", "Lady Ash" };
            HashSet<string> signatures = new HashSet<string>();
            HashSet<int> seeds = new HashSet<int>();
            HashSet<int> paletteSets = new HashSet<int>();
            HashSet<int> heights = new HashSet<int>();
            int even = 0, odd = 0;

            for (int i = 0; i < 6; i++)
            {
                LieutenantLook look;
                Assert.IsTrue(NemesisVisualLibrary.TryGet(i, out look), "TryGet(" + i + ")");
                string displayName = bossNames[i];

                GameObject root = new GameObject("BossRoot_" + look.Id);
                root.transform.position = new Vector3(i * 2f, 0f, 0f);
                root.SetActive(false);
                _spawned.Add(root);
                NpcCharacterPresenter presenter = root.AddComponent<NpcCharacterPresenter>();
                Assert.IsFalse(presenter.UseCustomRecipe, look.Id + ": presenter starts in preset mode");
                Assert.IsTrue(NemesisVisualLibrary.ApplyById(presenter, look.Id, displayName), look.Id + ": ApplyById returns true");

                // Apply only configures the presenter (custom-recipe mode, archetype Customer, seed/name/height/yaw)
                Assert.IsTrue(presenter.UseCustomRecipe, look.Id + ": custom-recipe mode on");
                Assert.AreEqual(CharacterArchetype.Customer, presenter.CustomArchetype, look.Id + ": civilian Customer archetype");
                Assert.AreEqual(look.Seed, presenter.CustomSeed, look.Id + ": customSeed");
                Assert.AreEqual(displayName, presenter.CustomDisplayName, look.Id + ": customDisplayName = Core boss name");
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
                // 4-limb walk animator, nameplate = Core boss name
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
                Assert.That(model.localScale.x, Is.EqualTo(expectedScale).Within(1e-3f), look.Id + ": model scaled to the boss height");

                CharacterNameplate[] plates = pc.gameObject.GetComponentsInChildren<CharacterNameplate>(true);
                Assert.AreEqual(1, plates.Length, look.Id + ": exactly one nameplate");
                Assert.AreEqual(displayName, plates[0].DisplayText, look.Id + ": nameplate text = the Core boss name passed to ApplyById");
                Assert.AreSame(pc.HeadAnchor, plates[0].HeadAnchor, look.Id + ": nameplate bound to HeadAnchor");

                // distinctness
                string sig = pc.ModelKey + "|" + recipe.Palette.skin + "|" + recipe.Palette.top + "|" + recipe.Palette.bottom + "|" + recipe.Build + "|" + recipe.Hat + "|"
                    + recipe.Hair + "|" + recipe.Top + "|" + recipe.Shoes + "|" + recipe.Accessory + "|" + recipe.FacialHair;
                Assert.IsTrue(signatures.Add(sig), look.Id + ": look signature unique (" + sig + ")");
                Assert.IsTrue(seeds.Add(look.Seed), look.Id + ": seed unique");
                heights.Add((int)Math.Round(look.Height * 100f));
                int pal = PaletteIndex(recipe);
                Assert.GreaterOrEqual(pal, 0, look.Id + ": maps to one of the 9 customer palette sets");
                paletteSets.Add(pal);
            }

            Assert.AreEqual(6, signatures.Count, "6 distinct look signatures");
            Assert.AreEqual(6, seeds.Count, "6 distinct seeds");
            Assert.AreEqual(6, paletteSets.Count, "6 distinct customer palette sets (one per boss)");
            Assert.AreEqual(6, heights.Count, "6 distinct boss heights");
            Assert.AreEqual(3, even, "3 bosses on the CustomerA model");
            Assert.AreEqual(3, odd, "3 bosses on the CustomerB model");
        }

        [Test]
        public void NemesisLibrary_Apply_BlankNameKeepsGenerated_AndInvalidArgsReturnFalse()
        {
            NemesisVisualLibrary.ResetCache();

            // blank name -> the generated customer name stays (and lands on the nameplate)
            GameObject root = new GameObject("BossRoot_blank");
            root.SetActive(false);
            _spawned.Add(root);
            NpcCharacterPresenter presenter = root.AddComponent<NpcCharacterPresenter>();
            Assert.IsTrue(NemesisVisualLibrary.Apply(presenter, 3, "   "), "Apply(3, blank) true");
            LieutenantLook look3;
            NemesisVisualLibrary.TryGet(3, out look3);
            Assert.AreEqual("nem_04", look3.Id, "index 3 = nem_04 (ghost)");
            Assert.AreEqual(look3.Seed, presenter.CustomSeed, "ghost seed applied");
            string generated = CharacterRecipeGenerator.Customer(look3.Seed).DisplayName;
            Assert.AreEqual(generated, presenter.BuildRecipe().DisplayName, "blank Core name keeps the generated customer name");
            root.SetActive(true);
            ProceduralCharacter pc = presenter.EnsureCharacter();
            Assert.IsNotNull(pc, "blank-name character built via presenter.EnsureCharacter()");
            Assert.AreSame(pc, presenter.Character, "presenter.Character exposes the built character");
            Assert.AreEqual(generated, pc.DisplayName, "blank name -> generated name on the character");
            Assert.AreEqual(generated, pc.gameObject.GetComponentInChildren<CharacterNameplate>(true).DisplayText, "blank name -> generated nameplate");
            Assert.AreEqual(6, pc.Renderers.Length, "ghost spawned on the model path");

            // ApplyById by Core id
            GameObject byIdRoot = new GameObject("BossRoot_byId");
            byIdRoot.SetActive(false);
            _spawned.Add(byIdRoot);
            NpcCharacterPresenter byId = byIdRoot.AddComponent<NpcCharacterPresenter>();
            Assert.IsTrue(NemesisVisualLibrary.ApplyById(byId, "nem_03", "The Butcher"), "ApplyById(nem_03) true");
            Assert.AreEqual(NemesisVisualLibrary.SeedFor(2), byId.CustomSeed, "ApplyById uses the nem_03 row (index 2)");
            Assert.AreEqual(NemesisVisualLibrary.HeightFor(2), byId.CustomHeight, "ApplyById height");
            Assert.AreEqual("The Butcher", byId.CustomDisplayName, "ApplyById name");

            // invalid arguments: false, presenter left in preset mode
            GameObject badRoot = new GameObject("BossRoot_bad");
            badRoot.SetActive(false);
            _spawned.Add(badRoot);
            NpcCharacterPresenter bad = badRoot.AddComponent<NpcCharacterPresenter>();
            Assert.IsFalse(NemesisVisualLibrary.Apply(null, 0, "x"), "Apply(null presenter) false");
            Assert.IsFalse(NemesisVisualLibrary.Apply(bad, -1, "x"), "Apply(-1) false");
            Assert.IsFalse(NemesisVisualLibrary.Apply(bad, 6, "x"), "Apply(6) false");
            Assert.IsFalse(NemesisVisualLibrary.Apply(bad, 99, "x"), "Apply(99) false");
            Assert.IsFalse(NemesisVisualLibrary.ApplyById(null, "nem_01", "x"), "ApplyById(null presenter) false");
            Assert.IsFalse(NemesisVisualLibrary.ApplyById(bad, "nem_99", "x"), "ApplyById(unknown id) false");
            Assert.IsFalse(NemesisVisualLibrary.ApplyById(bad, "lt_01", "x"), "ApplyById(lieutenant id) false");
            Assert.IsFalse(NemesisVisualLibrary.ApplyById(bad, null, "x"), "ApplyById(null id) false");
            Assert.IsFalse(bad.UseCustomRecipe, "failed Apply leaves the presenter in preset mode");
            Assert.AreEqual(0, bad.CustomSeed, "failed Apply leaves customSeed untouched");
            Assert.IsNull(bad.Character, "failed Apply builds nothing");
        }
    }
}
