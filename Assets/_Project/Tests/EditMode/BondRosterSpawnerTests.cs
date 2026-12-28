#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Underlord.Core;
using Underlord.Gameplay;
using Underlord.Gameplay.Characters;
using Underlord.Gameplay.Characters.Nameplates;
using Underlord.Gameplay.WorldUI;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// T-14 "bond NPC spawner" — EditMode checks for BondRosterSpawner and the NpcCharacterPresenter
    /// fixed-model mode on the REAL seeded content: the GameDatabase asset (20 playable characters,
    /// 8 cities, 16 NPC bonds derived in BuildCatalog) and the imported Char_* character models
    /// (Resources/Characters/Char_&lt;bondId&gt;.fbx) + character-models.json manifest.
    ///
    /// EditMode rules: AddComponent / SetActive do NOT run Awake, OnEnable or Update outside play mode,
    /// so the tests call the spawner's public RefreshNow() and (for the event / hook checks) the private
    /// OnEnable / OnDisable / OnDestroy / Update hooks via reflection; the spawner itself builds each
    /// bond body through NpcCharacterPresenter.EnsureCharacter() (the public call Awake makes in play
    /// mode). Time.deltaTime is 0 in EditMode, so Update() never advances the refresh timer here.
    ///
    /// CANONICAL COPY: Assets/_Project/Tests/EditMode/BondRosterSpawnerTests.cs; byte-identical mirror at
    /// Tools/CharacterVerifier/UnityEditMode/BondRosterSpawnerTests.cs (keep in sync with `cmp`).
    /// The whole file is wrapped in #if UNITY_EDITOR so Tools/CoreVerifier (no UnityEngine, no UNITY_EDITOR)
    /// compiles it to nothing and stays green without a csproj exclude.
    /// Nothing here modifies assets: created roots are destroyed in TearDown.
    /// </summary>
    [TestFixture]
    public class BondRosterSpawnerTests
    {
        private const string DatabaseAssetPath = "Assets/_Project/Data/GameDatabase.asset";
        private const string ManifestTextResource = "Characters/character-models";
        private const string Ashford = "ashford";
        private const string CityB = "city_b";
        private const string Caldera = "caldera";
        private const string StJude = "st_jude";
        private const string CedarCrest = "cedar_crest";
        private const string NewYork = "new_york";

        private static readonly MethodInfo OnEnableMethod = typeof(BondRosterSpawner).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly MethodInfo OnDisableMethod = typeof(BondRosterSpawner).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly MethodInfo OnDestroyMethod = typeof(BondRosterSpawner).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly MethodInfo UpdateMethod = typeof(BondRosterSpawner).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly PropertyInfo InstanceProperty = typeof(GameManager).GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);

        private readonly List<GameObject> _created = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            GameEvents.Reset();
            InstanceProperty.SetValue(null, null);
            CharacterModelLibrary.ResetCache();
            _created.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            InstanceProperty.SetValue(null, null);
            for (int i = _created.Count - 1; i >= 0; i--)
            {
                if (_created[i] != null) UnityEngine.Object.DestroyImmediate(_created[i]);
            }
            _created.Clear();
            GameEvents.Reset();
            InstanceProperty.SetValue(null, null);
            CharacterModelLibrary.ResetCache();
        }

        // ---------------------------------------------------------------------------------------------
        //  helpers
        // ---------------------------------------------------------------------------------------------

        private static WorldCatalog SeededCatalog()
        {
            GameDatabaseAsset db = AssetDatabase.LoadAssetAtPath<GameDatabaseAsset>(DatabaseAssetPath);
            Assert.IsNotNull(db, "GameDatabase asset loads (" + DatabaseAssetPath + ")");
            return db.BuildCatalog();
        }

        private static string ManifestText()
        {
            TextAsset asset = Resources.Load<TextAsset>(ManifestTextResource);
            Assert.IsNotNull(asset, "Resources.Load<TextAsset>('" + ManifestTextResource + "') — character-models.json must sit in Assets/_Project/Resources/Characters/");
            return asset.text;
        }

        private GameManager NewSeededGame(WorldCatalog catalog, string characterId)
        {
            GameManager gm = new GameManager(new BalanceConfig { startingCityId = Ashford }, catalog);
            if (characterId == null) gm.NewGame();
            else gm.NewGame(characterId);
            InstanceProperty.SetValue(null, gm);
            return gm;
        }

        private BondRosterSpawner NewSpawner(string name, Vector3 position, float yawDeg, Transform anchor = null,
            string cityOverride = "", bool followGameClock = true, float refreshSeconds = 1.5f, float spacing = BondRosterSpawner.DefaultOffset, bool activate = true)
        {
            GameObject go = new GameObject(name);
            _created.Add(go);
            go.transform.position = position;
            go.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            go.SetActive(false);
            BondRosterSpawner spawner = go.AddComponent<BondRosterSpawner>();
            spawner.Configure(anchor, cityOverride, followGameClock, refreshSeconds, spacing);
            if (activate) go.SetActive(true);
            return spawner;
        }

        private static GameObject Child(BondRosterSpawner spawner, string bondId)
        {
            Transform t = spawner.Anchor;
            for (int i = 0; i < t.childCount; i++)
            {
                if (t.GetChild(i).gameObject.name == BondRosterSpawner.SpawnedPrefix + bondId) return t.GetChild(i).gameObject;
            }
            return null;
        }

        private static int ChildCount(BondRosterSpawner spawner)
        {
            int n = 0;
            Transform t = spawner.Anchor;
            for (int i = 0; i < t.childCount; i++)
            {
                if (t.GetChild(i).gameObject.name.StartsWith(BondRosterSpawner.SpawnedPrefix, StringComparison.Ordinal)) n++;
            }
            return n;
        }

        private static void Invoke(MethodInfo method, object target)
        {
            method.Invoke(target, null);
        }

        // ---------------------------------------------------------------------------------------------
        //  1. pure ResolveBond on the real seeded catalog (20 mains -> 20 bonds)
        // ---------------------------------------------------------------------------------------------

        [Test]
        public void ResolveBond_RealSeededCatalog_All20Mains_OnlyInBondCity()
        {
            WorldCatalog cat = SeededCatalog();
            Assert.AreEqual(8, cat.cities.Count, "8 seeded cities");
            Assert.AreEqual(20, cat.playableCharacters.Count, "20 seeded playable characters");
            Assert.AreEqual(16, cat.bondCharacters.Count, "16 seeded NPC bond characters (the 4 cross-links are playables)");

            // spot checks from the dispatch / seed data
            BondSpawnInfo mac = BondRosterSpawner.ResolveBond(cat, StateFor("mac_tulley", Ashford), Ashford);
            Assert.IsNotNull(mac, "mac_tulley in ashford resolves");
            Assert.AreEqual("mac_tulley", mac.CharacterId, "mac: owning main");
            Assert.AreEqual("bridie_okane", mac.BondId, "mac -> bridie_okane");
            Assert.AreEqual("Bridie O'Kane", mac.DisplayName, "mac bond display name");
            Assert.AreEqual(Ashford, mac.CityId, "mac bond city");
            Assert.AreEqual("Char_bridie_okane", mac.ModelKey, "mac bond model key (playable cross-link)");
            Assert.IsTrue(mac.IsPlayable, "Bridie O'Kane is a playable cross-link");
            Assert.AreEqual("She knows the raid that took him", mac.Glance, "mac bond glance");

            BondSpawnInfo bridie = BondRosterSpawner.ResolveBond(cat, StateFor("bridie_okane", Ashford), Ashford);
            Assert.IsNotNull(bridie, "bridie_okane in ashford resolves");
            Assert.AreEqual("griff_doyle", bridie.BondId, "bridie -> griff_doyle");
            Assert.AreEqual("Griff Doyle", bridie.DisplayName, "bridie bond display name");
            Assert.AreEqual("Char_griff_doyle", bridie.ModelKey, "griff model key");
            Assert.IsFalse(bridie.IsPlayable, "Griff Doyle is an NPC bond");
            Assert.AreEqual("The cousin who really runs her still", bridie.Glance, "griff glance");
            Assert.IsNull(BondRosterSpawner.ResolveBond(cat, StateFor("bridie_okane", Ashford), Caldera), "bridie's bond is not in caldera");

            // dash_beaumont starts in city_b, his bond Connie Duchamp (playable) lives in caldera
            Assert.IsNull(BondRosterSpawner.ResolveBond(cat, StateFor("dash_beaumont", CityB), CityB), "dash: no bond NPC in his start city (city_b)");
            BondSpawnInfo dash = BondRosterSpawner.ResolveBond(cat, StateFor("dash_beaumont", Caldera), Caldera);
            Assert.IsNotNull(dash, "dash in caldera resolves");
            Assert.AreEqual("connie_duchamp", dash.BondId, "dash -> connie_duchamp");
            Assert.AreEqual("Connie Duchamp", dash.DisplayName, "connie display name");
            Assert.AreEqual("Char_connie_duchamp", dash.ModelKey, "connie model key");
            Assert.IsTrue(dash.IsPlayable, "Connie Duchamp is a playable cross-link");
            Assert.AreEqual("The cage boss who reads his numbers", dash.Glance, "connie glance");

            // simone <-> desmond in st_jude (both playable cross-links)
            BondSpawnInfo simone = BondRosterSpawner.ResolveBond(cat, StateFor("simone_beaumont", StJude), StJude);
            BondSpawnInfo desmond = BondRosterSpawner.ResolveBond(cat, StateFor("desmond_okane", StJude), StJude);
            Assert.IsNotNull(simone, "simone in st_jude resolves");
            Assert.IsNotNull(desmond, "desmond in st_jude resolves");
            Assert.AreEqual("desmond_okane", simone.BondId, "simone -> desmond_okane");
            Assert.AreEqual("Char_desmond_okane", simone.ModelKey, "simone bond model key");
            Assert.IsTrue(simone.IsPlayable, "desmond is a playable cross-link");
            Assert.AreEqual("simone_beaumont", desmond.BondId, "desmond -> simone_beaumont");
            Assert.AreEqual("Char_simone_beaumont", desmond.ModelKey, "desmond bond model key");
            Assert.IsTrue(desmond.IsPlayable, "simone is a playable cross-link");
            Assert.IsNull(BondRosterSpawner.ResolveBond(cat, StateFor("simone_beaumont", StJude), Ashford), "simone's bond is not in ashford");
            Assert.IsNull(BondRosterSpawner.ResolveBond(cat, StateFor("simone_beaumont", Ashford), Ashford), "simone in ashford: bond city is st_jude -> nothing");

            // New York characters: their bond only in new_york
            Assert.IsNull(BondRosterSpawner.ResolveBond(cat, StateFor("mo_baptiste", NewYork), Ashford), "mo: nothing in ashford");
            BondSpawnInfo mo = BondRosterSpawner.ResolveBond(cat, StateFor("mo_baptiste", NewYork), NewYork);
            Assert.IsNotNull(mo, "mo in new_york resolves");
            Assert.AreEqual("mel_osei", mo.BondId, "mo -> mel_osei");
            Assert.AreEqual("Mel Osei", mo.DisplayName, "mel display name");
            Assert.IsFalse(mo.IsPlayable, "Mel Osei is an NPC bond");
            Assert.AreEqual("The garden lawyer", mo.Glance, "mel glance");

            // legacy run / unknown character / missing inputs -> null
            Assert.IsNull(BondRosterSpawner.ResolveBond(cat, StateFor("", Ashford), Ashford), "legacy run (no characterId) -> null");
            Assert.IsNull(BondRosterSpawner.ResolveBond(cat, StateFor("nobody", Ashford), Ashford), "unknown character -> null");
            Assert.IsNull(BondRosterSpawner.ResolveBond(cat, StateFor("mac_tulley", Ashford), ""), "empty city -> null");
            Assert.IsNull(BondRosterSpawner.ResolveBond(cat, StateFor("mac_tulley", Ashford), null), "null city -> null");
            Assert.IsNull(BondRosterSpawner.ResolveBond(null, StateFor("mac_tulley", Ashford), Ashford), "null catalog -> null");
            Assert.IsNull(BondRosterSpawner.ResolveBond(cat, null, Ashford), "null state -> null");
            WorldState noPlayer = new WorldState();
            noPlayer.player = null;
            Assert.IsNull(BondRosterSpawner.ResolveBond(cat, noPlayer, Ashford), "null player -> null");

            // all 20 mains: bond resolves in the bond city only; ids / keys / names / playable flags / glances
            int playableBonds = 0;
            HashSet<string> bondIds = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> modelKeys = new HashSet<string>(StringComparer.Ordinal);
            int inStartCity = 0;
            for (int i = 0; i < cat.playableCharacters.Count; i++)
            {
                PlayableCharacterData main = cat.playableCharacters[i];
                BondSpawnInfo info = BondRosterSpawner.ResolveBond(cat, StateFor(main.id, main.bondCityId), main.bondCityId);
                Assert.IsNotNull(info, main.id + " resolves in its bond city " + main.bondCityId);
                Assert.AreEqual(main.id, info.CharacterId, main.id + ": CharacterId");
                Assert.AreEqual(main.bondId, info.BondId, main.id + ": BondId");
                Assert.AreEqual(main.bondDisplayName, info.DisplayName, main.id + ": DisplayName");
                Assert.AreEqual(main.bondCityId, info.CityId, main.id + ": CityId");
                Assert.AreEqual(main.bondModelKey, info.ModelKey, main.id + ": ModelKey");
                Assert.AreEqual("Char_" + main.bondId, info.ModelKey, main.id + ": ModelKey == Char_<bondId>");
                Assert.AreEqual(main.bondIsPlayable, info.IsPlayable, main.id + ": IsPlayable");
                Assert.AreEqual(main.bondGlance, info.Glance, main.id + ": Glance");
                if (info.IsPlayable) playableBonds++;
                bondIds.Add(info.BondId);
                modelKeys.Add(info.ModelKey);
                if (main.startCityId == main.bondCityId) inStartCity++;
                string otherCity = main.bondCityId == Ashford ? CityB : Ashford;
                Assert.IsNull(BondRosterSpawner.ResolveBond(cat, StateFor(main.id, main.bondCityId), otherCity), main.id + ": no bond NPC in " + otherCity);

                // the real imported model for every bond model key (2-renderer static Char_* FBX)
                GameObject model = Resources.Load<GameObject>("Characters/" + info.ModelKey);
                Assert.IsNotNull(model, "Resources/Characters/" + info.ModelKey + " is imported");
                Assert.IsNotNull(model.GetComponent<Renderer>(), info.ModelKey + ": Body renderer on the FBX root");
                Assert.IsNotNull(model.transform.Find("Head"), info.ModelKey + ": Head child (neck pivot)");
                Assert.IsNull(model.transform.Find("LegL"), info.ModelKey + ": static bond model has no limb children");
                Assert.IsNull(model.transform.Find("ArmL"), info.ModelKey + ": static bond model has no limb children");

                string subtitle = BondRosterSpawner.SubtitleFor(info.Glance);
                Assert.IsTrue(subtitle.StartsWith(BondRosterSpawner.SubtitlePrefix, StringComparison.Ordinal), main.id + ": subtitle starts with 'Bond · ' (" + subtitle + ")");
                Assert.LessOrEqual(subtitle.Length, WorldLabelFit.SubtitleMaxChars, main.id + ": subtitle fits the 44-char label cap (" + subtitle + ")");
            }
            Assert.AreEqual(4, playableBonds, "4 playable cross-link bonds (Bridie, Connie, Desmond, Simone)");
            Assert.AreEqual(20, bondIds.Count, "20 distinct bond ids across the 20 mains");
            Assert.AreEqual(20, modelKeys.Count, "20 distinct bond model keys");
            Assert.AreEqual(19, inStartCity, "19 of 20 bonds live in their main's start city (dash's bond is in caldera, he starts in city_b)");
        }

        private static WorldState StateFor(string characterId, string cityId)
        {
            WorldState s = new WorldState();
            s.player = new PlayerProgress();
            s.player.characterId = characterId;
            s.player.currentCityId = cityId;
            return s;
        }

        // ---------------------------------------------------------------------------------------------
        //  2. NpcCharacterPresenter fixed-model mode (ConfigureCustomModel / BuildCustomModelRecipe)
        // ---------------------------------------------------------------------------------------------

        [Test]
        public void Presenter_CustomModelKey_BuildsFixedStaticModel_Height_Name_Fallback()
        {
            // pure recipe builder
            CharacterRecipe recipe = NpcCharacterPresenter.BuildCustomModelRecipe("Char_griff_doyle", "Griff Doyle", 1.75f);
            Assert.IsNotNull(recipe, "BuildCustomModelRecipe returns a recipe");
            Assert.AreEqual("Char_griff_doyle", recipe.ModelKey, "recipe.ModelKey = the fixed key");
            Assert.AreEqual("Griff Doyle", recipe.DisplayName, "recipe.DisplayName = the display name");
            Assert.AreEqual(CharacterArchetype.Customer, recipe.Archetype, "base recipe = Customer (procedural fallback)");
            Assert.That(recipe.Height, Is.EqualTo(1.75f).Within(1e-3f), "recipe.Height = 1.75 m");
            Assert.AreEqual(CharacterPresets.HeightScaleFor(1.75f), recipe.HeightScale, "HeightScale = HeightScaleFor(1.75)");
            Assert.AreEqual("Char_griff_doyle", CharacterModelLibrary.ModelKeyFor(recipe), "ModelKeyFor returns the fixed key verbatim");
            Assert.IsNull(NpcCharacterPresenter.BuildCustomModelRecipe("", "X", 1.7f), "blank key -> null");
            Assert.IsNull(NpcCharacterPresenter.BuildCustomModelRecipe("   ", "X", 1.7f), "whitespace key -> null");
            Assert.IsNull(NpcCharacterPresenter.BuildCustomModelRecipe(null, "X", 1.7f), "null key -> null");
            CharacterRecipe noHeight = NpcCharacterPresenter.BuildCustomModelRecipe(" Char_bridie_okane ", "", 0f);
            Assert.IsNotNull(noHeight, "key is trimmed, blank name / zero height allowed");
            Assert.AreEqual("Char_bridie_okane", noHeight.ModelKey, "key trimmed");
            Assert.That(noHeight.Height, Is.EqualTo(CharacterPresets.CustomerDefaultHeight).Within(1e-3f), "height 0 -> Customer default 1.76 m");
            Assert.IsFalse(string.IsNullOrEmpty(noHeight.DisplayName), "blank name keeps the generated Customer name");
            Assert.That(NpcCharacterPresenter.BuildCustomModelRecipe("Char_x", "X", 0.4f).Height, Is.EqualTo(NpcCharacterPresenter.CustomMinHeight).Within(1e-3f), "height clamps up to 1.50");
            Assert.That(NpcCharacterPresenter.BuildCustomModelRecipe("Char_x", "X", 3.5f).Height, Is.EqualTo(NpcCharacterPresenter.CustomMaxHeight).Within(1e-3f), "height clamps down to 1.95");

            // presenter: ConfigureCustomModel on an inactive root, then EnsureCharacter (the Awake path in play mode)
            GameObject root = new GameObject("Bond_griff_doyle");
            _created.Add(root);
            root.SetActive(false);
            NpcCharacterPresenter presenter = root.AddComponent<NpcCharacterPresenter>();
            Assert.IsFalse(presenter.UseCustomModel, "default presenter is not in fixed-model mode");
            bool available = presenter.ConfigureCustomModel("Char_griff_doyle", "Griff Doyle", 1.75f);
            Assert.IsTrue(available, "ConfigureCustomModel returns true when the real Char_griff_doyle model is imported");
            Assert.IsTrue(presenter.UseCustomModel, "UseCustomModel on");
            Assert.IsFalse(presenter.UseCustomRecipe, "UseCustomRecipe stays off (fixed-model mode is its own mode)");
            Assert.AreEqual("Char_griff_doyle", presenter.CustomModelKey, "CustomModelKey");
            Assert.AreEqual("Griff Doyle", presenter.CustomDisplayName, "CustomDisplayName");
            Assert.That(presenter.CustomHeight, Is.EqualTo(1.75f).Within(1e-3f), "CustomHeight 1.75");
            CharacterRecipe built = presenter.BuildRecipe();
            Assert.AreEqual("Char_griff_doyle", built.ModelKey, "BuildRecipe -> fixed model recipe");

            ProceduralCharacter pc = presenter.EnsureCharacter();
            Assert.IsNotNull(pc, "EnsureCharacter built the character without Awake");
            Assert.AreSame(pc, presenter.EnsureCharacter(), "EnsureCharacter is idempotent (same character)");
            Assert.IsFalse(pc.IsPlayer, "a bond NPC is not the player");
            Assert.IsTrue(pc.UsesModel, "model path (Resources/Characters/Char_griff_doyle)");
            Assert.AreEqual("Char_griff_doyle", pc.ModelKey, "character model key");
            Assert.AreEqual("Griff Doyle", pc.DisplayName, "character DisplayName = bond name");
            Assert.AreEqual("Character_Customer_Griff Doyle", pc.gameObject.name, "body root name");
            Assert.That(pc.Height, Is.EqualTo(1.75f).Within(1e-3f), "character height 1.75 m (capsule / HeadAnchor sizing)");
            Assert.AreEqual(2, pc.Renderers.Length, "2 renderers (root Body + Head) — static bond model");
            Assert.IsNull(pc.gameObject.GetComponent<CharacterWalkAnimator>(), "no walk animator on the static bond model");
            Transform model = pc.transform.Find(CharacterModelLibrary.ModelObjectName);
            Assert.IsNotNull(model, "Model wrapper child");
            Assert.That(model.localScale.x, Is.EqualTo(1f).Within(1e-3f), "Char_* models render at scale 1 (DefaultHeight 0 -> natural height)");
            CapsuleCollider capsule = pc.gameObject.GetComponent<CapsuleCollider>();
            Assert.IsNotNull(capsule, "body keeps the default CapsuleCollider from CharacterAssembler.Spawn");
            Assert.That(capsule.height, Is.EqualTo(1.75f).Within(1e-3f), "capsule height = bond height 1.75");
            CharacterNameplate[] plates = pc.gameObject.GetComponentsInChildren<CharacterNameplate>(true);
            Assert.AreEqual(1, plates.Length, "one nameplate on the bond NPC");
            Assert.AreEqual("Griff Doyle", plates[0].DisplayText, "nameplate text = bond display name");

            // the spawner pattern: inactive root -> ConfigureCustomModel -> SetActive(true) -> Awake builds ONCE with the model
            GameObject live = new GameObject("Bond_bridie_okane");
            _created.Add(live);
            live.SetActive(false);
            NpcCharacterPresenter liveP = live.AddComponent<NpcCharacterPresenter>();
            Assert.IsTrue(liveP.ConfigureCustomModel("Char_bridie_okane", "Bridie O'Kane", 1.67f), "real Char_bridie_okane model available");
            live.SetActive(true); // Awake -> EnsureCharacter (builds the fixed model, not the default Darlene preset)
            ProceduralCharacter livePc = liveP.EnsureCharacter();
            Assert.IsNotNull(livePc, "character after activation (Awake -> EnsureCharacter)");
            Assert.AreEqual("Char_bridie_okane", livePc.ModelKey, "Awake built the fixed model key");
            Assert.IsTrue(livePc.UsesModel, "uses the model");
            Assert.AreEqual("Bridie O'Kane", livePc.DisplayName, "Awake picked the bond name");
            Assert.AreEqual("Bridie O'Kane", livePc.gameObject.GetComponentsInChildren<CharacterNameplate>(true)[0].DisplayText, "nameplate = bond name (not the preset Darlene)");
            Assert.AreEqual(1, livePc.gameObject.GetComponentsInChildren<CharacterNameplate>(true).Length, "one nameplate");

            // unknown model key: ConfigureCustomModel returns false, EnsureCharacter still builds (procedural fallback)
            GameObject unknown = new GameObject("Bond_nobody");
            _created.Add(unknown);
            unknown.SetActive(false);
            NpcCharacterPresenter unknownP = unknown.AddComponent<NpcCharacterPresenter>();
            Assert.IsFalse(unknownP.ConfigureCustomModel("Char_nobody", "Nobody Bond", 1.70f), "unknown model -> ConfigureCustomModel false");
            Assert.IsTrue(unknownP.UseCustomModel, "still fixed-model mode (the key is set)");
            ProceduralCharacter fallback = unknownP.EnsureCharacter();
            Assert.IsNotNull(fallback, "missing model still builds (no throw)");
            Assert.IsFalse(fallback.UsesModel, "falls back to the procedural Customer body");
            Assert.AreEqual("Char_nobody", fallback.ModelKey, "character still reports the requested key");
            Assert.AreEqual("Nobody Bond", fallback.DisplayName, "fallback keeps the name");
            Assert.AreEqual(2, fallback.Renderers.Length, "procedural fallback = body + head (2 renderers)");
            Assert.AreEqual("Nobody Bond", fallback.gameObject.GetComponentsInChildren<CharacterNameplate>(true)[0].DisplayText, "fallback nameplate");

            // mode switches: blank key clears, Configure (preset) / ConfigureCustom (seeded recipe) clear the fixed key
            GameObject modes = new GameObject("Modes");
            _created.Add(modes);
            modes.SetActive(false);
            NpcCharacterPresenter mp = modes.AddComponent<NpcCharacterPresenter>();
            Assert.IsFalse(mp.ConfigureCustomModel("", "X"), "blank key -> false");
            Assert.IsFalse(mp.UseCustomModel, "blank key -> fixed-model mode off");
            mp.ConfigureCustomModel("Char_griff_doyle", "Griff Doyle", 1.75f);
            mp.ConfigureCustom(CharacterArchetype.Customer, 5, "Recruit", 1.70f);
            Assert.IsFalse(mp.UseCustomModel, "ConfigureCustom switches back to the seeded custom recipe");
            Assert.IsTrue(mp.UseCustomRecipe, "UseCustomRecipe on");
            Assert.AreEqual("Recruit", mp.CustomDisplayName, "seeded recipe name");
            Assert.AreEqual("", mp.BuildRecipe().ModelKey, "seeded recipe -> Customer model by seed parity, no fixed model key");
            mp.ConfigureCustomModel("Char_griff_doyle", "Griff Doyle", 1.75f);
            Assert.AreEqual(CharacterArchetype.Customer, mp.CustomArchetype, "fixed-model recipe builds on a Customer base");
            mp.Configure(NpcCharacterPreset.Randy);
            Assert.IsFalse(mp.UseCustomModel, "Configure(preset) clears the fixed model key");
            Assert.IsFalse(mp.UseCustomRecipe, "Configure(preset) clears custom-recipe mode");
            Assert.AreEqual(NpcCharacterPreset.Randy, mp.Preset, "preset Randy");

            // root already carries a ProceduralCharacter: Init / Rebuild with the fixed-model recipe
            GameObject withRoot = new GameObject("RootChar");
            _created.Add(withRoot);
            withRoot.SetActive(false);
            ProceduralCharacter rootPc = withRoot.AddComponent<ProceduralCharacter>();
            NpcCharacterPresenter rootPresenter = withRoot.AddComponent<NpcCharacterPresenter>();
            rootPresenter.ConfigureCustomModel("Char_bridie_okane", "Bridie O'Kane", 1.67f);
            ProceduralCharacter got = rootPresenter.EnsureCharacter();
            Assert.AreSame(rootPc, got, "on-root presenter returns the root ProceduralCharacter");
            Assert.AreEqual("Char_bridie_okane", got.ModelKey, "on-root character built with the fixed model key");
            Assert.IsTrue(got.UsesModel, "on-root character uses the model");
            Assert.AreEqual("Bridie O'Kane", got.DisplayName, "on-root display name");
        }

        // ---------------------------------------------------------------------------------------------
        //  3. spawner: spawn in the bond city, slot placement, reuse, reposition, swap on a new character
        // ---------------------------------------------------------------------------------------------

        [Test]
        public void Spawner_SpawnsBondNpc_InBondCity_PlacesReusesAndSwaps()
        {
            WorldCatalog catalog = SeededCatalog();
            GameManager gm = NewSeededGame(catalog, "mac_tulley");
            Assert.AreEqual("mac_tulley", gm.State.player.characterId, "real Core flow: NewGame(mac_tulley)");
            Assert.AreEqual(Ashford, gm.State.player.currentCityId, "mac starts in ashford");

            Vector3 pos = new Vector3(10f, 0.1f, 20f);
            BondRosterSpawner spawner = NewSpawner("BondRoster", pos, 90f); // yaw 90 -> right = -Z
            Transform root = spawner.transform;
            Invoke(OnEnableMethod, spawner); // OnEnable: subscribes to OnStateReplaced + refreshes (EditMode never calls OnEnable)

            Assert.AreEqual(1, spawner.RefreshNow(), "mac_tulley in ashford -> the bond NPC is spawned");
            Assert.AreEqual(1, spawner.SpawnedCount, "SpawnedCount 1");
            Assert.AreEqual("bridie_okane", spawner.CurrentBondId, "CurrentBondId");
            Assert.AreEqual("mac_tulley", spawner.CurrentCharacterId, "CurrentCharacterId");
            Assert.AreSame(root, spawner.Anchor, "anchor defaults to own transform");
            Assert.AreEqual(1, ChildCount(spawner), "one child under the anchor");

            GameObject child = Child(spawner, "bridie_okane");
            Assert.IsNotNull(child, "child Bond_bridie_okane");
            Assert.AreSame(root, child.transform.parent, "child parented to the anchor");
            Vector3 right = root.right;
            Vector3 expected = pos + right * BondRosterSpawner.DefaultOffset;
            Assert.That(expected.x, Is.EqualTo(pos.x).Within(1e-4f), "yaw 90: right has no x");
            Assert.That(expected.z, Is.EqualTo(pos.z - 1.4f).Within(1e-4f), "1.4 m right of the anchor (yaw 90 -> -Z)");
            Assert.That(child.transform.position.x, Is.EqualTo(expected.x).Within(1e-3f), "child slot x = anchor + right * 1.4");
            Assert.That(child.transform.position.z, Is.EqualTo(expected.z).Within(1e-3f), "child slot z = anchor + right * 1.4");
            Assert.That(child.transform.position.y, Is.EqualTo(pos.y).Within(1e-4f), "child keeps the anchor height");
            Assert.That(Quaternion.Angle(child.transform.rotation, Quaternion.Euler(0f, 90f, 0f)), Is.LessThan(0.01f), "child faces the anchor yaw");
            Assert.That(BondRosterSpawner.SlotPosition(root, 1.4f).z, Is.EqualTo(pos.z - 1.4f).Within(1e-4f), "SlotPosition helper == anchor + right * spacing");

            // presenter in fixed-model mode on the real Char_bridie_okane model
            NpcCharacterPresenter presenter = child.GetComponent<NpcCharacterPresenter>();
            Assert.IsNotNull(presenter, "NpcCharacterPresenter on the child");
            Assert.IsTrue(presenter.UseCustomModel, "presenter fixed-model mode");
            Assert.IsFalse(presenter.UseCustomRecipe, "not the seeded custom-recipe mode");
            Assert.AreEqual("Char_bridie_okane", presenter.CustomModelKey, "presenter model key");
            Assert.AreEqual("Bridie O'Kane", presenter.CustomDisplayName, "presenter display name");
            Assert.That(presenter.CustomHeight, Is.EqualTo(1.67f).Within(1e-3f), "presenter height = manifest height 1.67 (Char_bridie_okane)");
            ProceduralCharacter pc = presenter.Character;
            Assert.IsNotNull(pc, "character built by the spawner (EnsureCharacter, no Awake needed)");
            Assert.IsFalse(pc.IsPlayer, "the bond NPC is not the player");
            Assert.IsTrue(pc.UsesModel, "uses the Char_bridie_okane model");
            Assert.AreEqual("Char_bridie_okane", pc.ModelKey, "character model key");
            Assert.AreEqual("Bridie O'Kane", pc.DisplayName, "character name");
            Assert.AreEqual(2, pc.Renderers.Length, "2 renderers (root Body + Head)");
            Assert.IsNull(pc.gameObject.GetComponent<CharacterWalkAnimator>(), "static: no walk animator");
            Assert.That(pc.Height, Is.EqualTo(1.67f).Within(1e-3f), "character height = manifest 1.67");
            CharacterNameplate[] plates = pc.gameObject.GetComponentsInChildren<CharacterNameplate>(true);
            Assert.AreEqual(1, plates.Length, "one nameplate");
            Assert.AreEqual("Bridie O'Kane", plates[0].DisplayText, "nameplate shows the bond name");
            WorldTitleTag tag = child.GetComponent<WorldTitleTag>();
            Assert.IsNotNull(tag, "WorldTitleTag on the child");
            Assert.AreEqual("Bridie O'Kane", tag.Title, "tag title = bond name");
            Assert.AreEqual("Bond \u00B7 She knows the raid that took him", tag.Subtitle, "tag subtitle = 'Bond · <glance>' (fits in 44)");
            Assert.IsNull(child.GetComponent<Collider>(), "the child root (what gameplay code finds) has no collider");

            // idempotent refresh: same child, same character, no second nameplate
            Assert.AreEqual(1, spawner.RefreshNow(), "second RefreshNow -> still 1");
            Assert.AreSame(child, Child(spawner, "bridie_okane"), "child reused (same GameObject)");
            Assert.AreSame(pc, child.GetComponent<NpcCharacterPresenter>().Character, "character reused (not rebuilt)");
            Assert.AreEqual(1, ChildCount(spawner), "still one child");

            // moving the anchor repositions the reused child
            Vector3 moved = new Vector3(-4f, 0f, 6f);
            root.position = moved;
            Assert.AreEqual(1, spawner.RefreshNow(), "after moving the anchor -> still 1");
            Assert.AreSame(child, Child(spawner, "bridie_okane"), "same child instance after the anchor move");
            Vector3 expectedMoved = moved + root.right * BondRosterSpawner.DefaultOffset;
            Assert.That(child.transform.position.x, Is.EqualTo(expectedMoved.x).Within(1e-3f), "child followed the anchor (x)");
            Assert.That(child.transform.position.z, Is.EqualTo(expectedMoved.z).Within(1e-3f), "child followed the anchor (z)");

            // state replaced via NewGame(bridie_okane): OnStateReplaced -> old bond despawned, her bond (Griff) spawned
            gm.NewGame("bridie_okane");
            Assert.AreEqual(1, spawner.SpawnedCount, "NewGame(bridie_okane) -> OnStateReplaced -> refreshed");
            Assert.AreEqual("griff_doyle", spawner.CurrentBondId, "bridie_okane's bond is Griff Doyle");
            Assert.AreEqual("bridie_okane", spawner.CurrentCharacterId, "owning main = bridie_okane");
            Assert.IsNull(Child(spawner, "bridie_okane"), "previous bond child despawned");
            GameObject griff = Child(spawner, "griff_doyle");
            Assert.IsNotNull(griff, "child Bond_griff_doyle");
            NpcCharacterPresenter griffP = griff.GetComponent<NpcCharacterPresenter>();
            Assert.AreEqual("Char_griff_doyle", griffP.CustomModelKey, "Griff model key");
            Assert.That(griffP.CustomHeight, Is.EqualTo(1.75f).Within(1e-3f), "Griff manifest height 1.75");
            Assert.AreEqual("Griff Doyle", griffP.Character.DisplayName, "Griff display name");
            Assert.AreEqual("Char_griff_doyle", griffP.Character.ModelKey, "Griff model");
            Assert.IsFalse(griffP.Character.IsPlayer, "decorative NPC");
            Assert.AreEqual("Bond \u00B7 The cousin who really runs her still", griff.GetComponent<WorldTitleTag>().Subtitle, "Griff subtitle");
            Assert.AreEqual("Griff Doyle", griffP.Character.gameObject.GetComponentsInChildren<CharacterNameplate>(true)[0].DisplayText, "Griff nameplate");

            // explicit anchor override: position / yaw come from the anchor, not from the component's own transform
            GameObject anchorGo = new GameObject("Anchor");
            _created.Add(anchorGo);
            anchorGo.transform.position = new Vector3(5f, 0f, -1f);
            anchorGo.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
            BondRosterSpawner over = NewSpawner("Roster2", new Vector3(99f, 0f, 99f), 45f, anchorGo.transform, "", true, 1.5f, 1.0f, false);
            Assert.AreEqual(1, over.RefreshNow(), "anchor override spawner -> 1");
            GameObject g2 = Child(over, "griff_doyle");
            Assert.IsNotNull(g2, "child under the anchor override");
            Assert.AreSame(anchorGo.transform, g2.transform.parent, "parented to the override anchor");
            Assert.That(g2.transform.position.x, Is.EqualTo(6f).Within(1e-3f), "anchor override position + right * spacing (x = 6)");
            Assert.That(g2.transform.position.z, Is.EqualTo(-1f).Within(1e-3f), "anchor override position (z = -1)");
            Assert.That(Quaternion.Angle(g2.transform.rotation, Quaternion.Euler(0f, 0f, 0f)), Is.LessThan(0.01f), "child faces the anchor yaw (0), not the component yaw (45)");
        }

        // ---------------------------------------------------------------------------------------------
        //  4. only the bond's own city; playable cross-links are still the same decorative NPC; overrides
        // ---------------------------------------------------------------------------------------------

        [Test]
        public void Spawner_OnlyBondCity_CrossLinkIsDecorative_AndCityOverride()
        {
            WorldCatalog catalog = SeededCatalog();
            GameManager gm = NewSeededGame(catalog, "dash_beaumont"); // starts in city_b (Red Mesa), bond Connie Duchamp in caldera
            Assert.AreEqual(CityB, gm.State.player.currentCityId, "dash starts in city_b");

            BondRosterSpawner spawner = NewSpawner("BondRoster", Vector3.zero, 0f, null, "", true, 1.5f, BondRosterSpawner.DefaultOffset, false);
            Assert.AreEqual(0, spawner.RefreshNow(), "dash in city_b: his bond lives in caldera -> nobody");
            Assert.AreEqual(0, spawner.SpawnedCount, "SpawnedCount 0");
            Assert.AreEqual("", spawner.CurrentBondId, "CurrentBondId empty");
            Assert.AreEqual(0, ChildCount(spawner), "no children");

            // travel to caldera -> Connie Duchamp (a playable cross-link, still spawned as the decorative bond NPC)
            gm.State.player.currentCityId = Caldera;
            Assert.AreEqual(1, spawner.RefreshNow(), "in caldera -> the bond NPC spawns");
            Assert.AreEqual("connie_duchamp", spawner.CurrentBondId, "dash's bond = connie_duchamp");
            GameObject connie = Child(spawner, "connie_duchamp");
            Assert.IsNotNull(connie, "child Bond_connie_duchamp");
            NpcCharacterPresenter cp = connie.GetComponent<NpcCharacterPresenter>();
            Assert.AreEqual("Char_connie_duchamp", cp.CustomModelKey, "Connie model key");
            Assert.That(cp.CustomHeight, Is.EqualTo(1.64f).Within(1e-3f), "Connie manifest height 1.64");
            Assert.IsTrue(cp.Character.UsesModel, "uses the Char_connie_duchamp model");
            Assert.IsFalse(cp.Character.IsPlayer, "the cross-link bond is a decorative NPC here, not the player");
            Assert.AreEqual("Connie Duchamp", cp.Character.DisplayName, "bond display name on the nameplate");
            Assert.AreEqual("Bond \u00B7 The cage boss who reads his numbers", connie.GetComponent<WorldTitleTag>().Subtitle, "Connie subtitle");

            // leave the bond city -> despawn
            gm.State.player.currentCityId = CityB;
            Assert.AreEqual(0, spawner.RefreshNow(), "back in city_b -> despawned");
            Assert.AreEqual(0, ChildCount(spawner), "child removed");
            Assert.AreEqual("", spawner.CurrentBondId, "CurrentBondId cleared");

            // cityIdOverride: independent of the player's city (e.g. an editor/scene wired for caldera)
            spawner.Configure(null, Caldera, true, 1.5f);
            Assert.AreEqual(1, spawner.RefreshNow(), "cityIdOverride caldera while the player is in city_b -> 1");
            Assert.IsNotNull(Child(spawner, "connie_duchamp"), "Connie spawned through the override");
            spawner.Configure(null, Ashford, true, 1.5f);
            Assert.AreEqual(0, spawner.RefreshNow(), "cityIdOverride ashford -> dash's bond is not there -> 0");
            spawner.Configure(null, "", true, 1.5f);

            // New York: mo_baptiste -> Mel Osei only in new_york
            gm.NewGame("mo_baptiste");
            Assert.AreEqual(NewYork, gm.State.player.currentCityId, "mo starts in new_york");
            Assert.AreEqual(1, spawner.RefreshNow(), "mo in new_york -> his bond (Mel Osei) spawns");
            Assert.AreEqual("mel_osei", spawner.CurrentBondId, "mo's bond = mel_osei (new_york)");
            Assert.IsNotNull(Child(spawner, "mel_osei"), "child Bond_mel_osei");
            gm.State.player.currentCityId = Ashford;
            Assert.AreEqual(0, spawner.RefreshNow(), "mo in ashford -> no bond NPC");
            gm.State.player.currentCityId = CityB;
            Assert.AreEqual(0, spawner.RefreshNow(), "mo in city_b -> no bond NPC");
            gm.State.player.currentCityId = NewYork;
            Assert.AreEqual(1, spawner.RefreshNow(), "mo back in new_york -> 1");

            // simone <-> desmond: both directions in st_jude, still decorative
            gm.NewGame("simone_beaumont");
            Assert.AreEqual(StJude, gm.State.player.currentCityId, "simone starts in st_jude");
            Assert.AreEqual(1, spawner.RefreshNow(), "simone in st_jude -> desmond spawned");
            Assert.AreEqual("desmond_okane", spawner.CurrentBondId, "simone's bond = desmond_okane");
            Assert.AreEqual("Char_desmond_okane", Child(spawner, "desmond_okane").GetComponent<NpcCharacterPresenter>().CustomModelKey, "desmond model key");
            gm.State.player.currentCityId = Ashford;
            Assert.AreEqual(0, spawner.RefreshNow(), "simone in ashford -> 0");

            gm.NewGame("simone_beaumont"); // state replace resets the city to st_jude
            Assert.AreEqual(1, spawner.RefreshNow(), "NewGame(simone) again -> 1 (back in st_jude)");
            gm.NewGame("desmond_okane");
            Assert.AreEqual(1, spawner.RefreshNow(), "NewGame(desmond_okane) -> 1");
            Assert.AreEqual("simone_beaumont", spawner.CurrentBondId, "desmond's bond = simone_beaumont");
            Assert.IsFalse(Child(spawner, "simone_beaumont").GetComponent<NpcCharacterPresenter>().Character.IsPlayer, "Simone is a decorative NPC, not the player");

            // legacy run: no characterId -> no bond, no throw
            gm.NewGame();
            Assert.AreEqual("", gm.State.player.characterId, "legacy NewGame(): characterId empty");
            Assert.AreEqual(0, spawner.RefreshNow(), "legacy run -> 0");
            Assert.AreEqual(0, ChildCount(spawner), "no children in a legacy run");
        }

        // ---------------------------------------------------------------------------------------------
        //  5. events / state replace / disable / destroy / null GameManager (EditMode: no Update ticking)
        // ---------------------------------------------------------------------------------------------

        [Test]
        public void Spawner_Events_StateReplace_DisableDestroy_AndNullGame()
        {
            WorldCatalog catalog = SeededCatalog();
            GameManager gm = NewSeededGame(catalog, "jules_corrigan"); // cedar_crest -> gwen_corrigan
            BondRosterSpawner spawner = NewSpawner("BondRoster", new Vector3(1f, 0f, 1f), 0f, null, "", true, 1.5f, BondRosterSpawner.DefaultOffset, false);

            // OnEnable: subscribes + refreshes (EditMode never calls OnEnable by itself)
            Invoke(OnEnableMethod, spawner);
            Assert.AreEqual(1, spawner.SpawnedCount, "OnEnable with jules_corrigan in cedar_crest -> gwen spawned");
            Assert.AreEqual("gwen_corrigan", spawner.CurrentBondId, "gwen_corrigan");
            Assert.IsNotNull(Child(spawner, "gwen_corrigan"), "child Bond_gwen_corrigan");

            // state replaced (NewGame with another character) -> immediate refresh: swap the bond
            gm.NewGame("mac_tulley");
            Assert.AreEqual(1, spawner.SpawnedCount, "NewGame(mac_tulley) -> OnStateReplaced refreshed");
            Assert.AreEqual("bridie_okane", spawner.CurrentBondId, "now bridie_okane");
            Assert.IsNull(Child(spawner, "gwen_corrigan"), "gwen despawned");
            Assert.IsNotNull(Child(spawner, "bridie_okane"), "bridie spawned");

            // state replaced (legacy NewGame()) -> no character -> despawn
            gm.NewGame();
            Assert.AreEqual(0, spawner.SpawnedCount, "legacy NewGame() -> bond despawned");
            Assert.AreEqual(0, ChildCount(spawner), "no children");

            // state replaced again -> bond back
            gm.NewGame("mac_tulley");
            Assert.AreEqual(1, spawner.SpawnedCount, "NewGame(mac_tulley) again -> 1");

            // silent character edit (no event): EditMode Time.deltaTime is 0 so Update never ticks; RefreshNow picks it up
            gm.State.player.characterId = "joe_teller";   // joe's bond abel_teller is also in ashford
            Invoke(UpdateMethod, spawner);
            Assert.AreEqual("bridie_okane", spawner.CurrentBondId, "Update in EditMode (deltaTime 0) does not refresh");
            Assert.AreEqual(1, spawner.RefreshNow(), "manual RefreshNow picks the silent edit up");
            Assert.AreEqual("abel_teller", spawner.CurrentBondId, "joe's bond abel_teller");

            // followGameClock = false: Update never refreshes; manual RefreshNow still works
            spawner.Configure(null, "", false, 1.5f);
            gm.State.player.characterId = "mac_tulley";   // silent edit
            Invoke(UpdateMethod, spawner);
            Invoke(UpdateMethod, spawner);
            Assert.AreEqual("abel_teller", spawner.CurrentBondId, "followGameClock false -> Update does nothing");
            Invoke(UpdateMethod, spawner);
            Assert.AreEqual("abel_teller", spawner.CurrentBondId, "Update still does nothing");
            Assert.AreEqual(1, spawner.RefreshNow(), "manual RefreshNow still works");
            Assert.AreEqual("bridie_okane", spawner.CurrentBondId, "manual RefreshNow picked the silent edit up");
            spawner.Configure(null, "", true, 1.5f);

            // OnDisable unsubscribes: state replacement no longer refreshes; manual RefreshNow still works
            Invoke(OnDisableMethod, spawner);
            gm.NewGame("jules_corrigan");
            Assert.AreEqual("bridie_okane", spawner.CurrentBondId, "disabled spawner ignores OnStateReplaced");
            Assert.AreEqual(1, spawner.RefreshNow(), "manual RefreshNow still reconciles while disabled");
            Assert.AreEqual("gwen_corrigan", spawner.CurrentBondId, "gwen after the manual refresh");

            // OnDestroy: unsubscribes + despawns
            Invoke(OnEnableMethod, spawner);
            Assert.AreEqual(1, spawner.SpawnedCount, "re-enabled -> gwen");
            Invoke(OnDestroyMethod, spawner);
            Assert.AreEqual(0, spawner.SpawnedCount, "OnDestroy despawns the bond NPC");
            Assert.AreEqual(0, ChildCount(spawner), "no children after OnDestroy");
            gm.NewGame("mac_tulley");
            Assert.AreEqual(0, spawner.SpawnedCount, "after OnDestroy the state replace is ignored");

            // null GameManager / GameManager without a state / back again
            BondRosterSpawner other = NewSpawner("BondRoster2", Vector3.zero, 0f, null, "", true, 1.5f, BondRosterSpawner.DefaultOffset, false);
            InstanceProperty.SetValue(null, gm);
            Assert.AreEqual(1, other.RefreshNow(), "sanity: bond spawns with the game attached");
            InstanceProperty.SetValue(null, null);
            Assert.AreEqual(0, other.RefreshNow(), "no GameManager -> 0");
            Assert.AreEqual(0, other.SpawnedCount, "existing child despawned without a game");
            Assert.AreEqual(0, ChildCount(other), "no children without a game");
            GameManager empty = new GameManager(new BalanceConfig(), new WorldCatalog());
            InstanceProperty.SetValue(null, empty);
            Assert.AreEqual(0, other.RefreshNow(), "GameManager without State -> 0");
            InstanceProperty.SetValue(null, gm);
            Assert.AreEqual(1, other.RefreshNow(), "real state again -> 1");
        }

        // ---------------------------------------------------------------------------------------------
        //  6. unknown model fallback, manifest height, subtitle fitting
        // ---------------------------------------------------------------------------------------------

        [Test]
        public void Spawner_UnknownModel_FallsBack_ManifestHeight_AndSubtitleFit()
        {
            // pure HeightFromManifest on the real manifest
            string text = ManifestText();
            Assert.That(BondRosterSpawner.HeightFromManifest(text, "Char_griff_doyle"), Is.EqualTo(1.75f).Within(1e-3f), "Char_griff_doyle height 1.75");
            Assert.That(BondRosterSpawner.HeightFromManifest(text, "Char_mel_osei"), Is.EqualTo(1.73f).Within(1e-3f), "Char_mel_osei height 1.73");
            Assert.That(BondRosterSpawner.HeightFromManifest(text, "Char_trix_salazar"), Is.EqualTo(1.70f).Within(1e-3f), "Char_trix_salazar height 1.70");
            Assert.That(BondRosterSpawner.HeightFromManifest(text, "Char_mac_tulley"), Is.EqualTo(1.78f).Within(1e-3f), "Char_mac_tulley height 1.78");
            Assert.That(BondRosterSpawner.HeightFromManifest(text, "Darlene"), Is.EqualTo(1.68f).Within(1e-3f), "base model Darlene height 1.68");
            Assert.AreEqual(0f, BondRosterSpawner.HeightFromManifest(text, "Char_nobody"), "unknown key -> 0");
            Assert.AreEqual(0f, BondRosterSpawner.HeightFromManifest(text, ""), "empty key -> 0");
            Assert.AreEqual(0f, BondRosterSpawner.HeightFromManifest(null, "Char_griff_doyle"), "null manifest -> 0");
            Assert.AreEqual(0f, BondRosterSpawner.HeightFromManifest("not json at all", "Char_griff_doyle"), "garbage manifest -> 0");
            Assert.AreEqual(0f, BondRosterSpawner.HeightFromManifest("{\"x\": {\"key\": \"Char_x\"}}", "Char_x"), "entry without height -> 0");

            // subtitle fitting (WorldLabelFit, 44-char cap)
            Assert.AreEqual("Bond", BondRosterSpawner.SubtitleFor(null), "null glance -> 'Bond'");
            Assert.AreEqual("Bond", BondRosterSpawner.SubtitleFor("   "), "blank glance -> 'Bond'");
            Assert.AreEqual("Bond \u00B7 The feed-store owner", BondRosterSpawner.SubtitleFor("The feed-store owner"), "short glance passes through");
            string longGlance = "Her old partner-in-shifts; keeps her daughter"; // 45 chars -> 52 with the prefix
            string fitted = BondRosterSpawner.SubtitleFor(longGlance);
            Assert.LessOrEqual(fitted.Length, WorldLabelFit.SubtitleMaxChars, "long glance fitted to the 44-char subtitle cap (" + fitted + ")");
            Assert.IsTrue(fitted.StartsWith("Bond \u00B7 Her old partner-in-shifts", StringComparison.Ordinal), "fit keeps whole words: " + fitted);
            Assert.IsTrue(fitted.EndsWith(WorldLabelFit.Ellipsis, StringComparison.Ordinal), "cut text ends with the ellipsis: " + fitted);
            Assert.AreEqual(WorldLabelFit.Subtitle("Bond \u00B7 " + longGlance), fitted, "SubtitleFor == WorldLabelFit.Subtitle('Bond · ' + glance)");

            // unknown model key on the bond: still spawns the decorative NPC on the procedural Customer fallback
            WorldCatalog cat = SeededCatalog();
            PlayableCharacterData mac = cat.FindPlayableCharacter("mac_tulley");
            Assert.IsNotNull(mac, "mac_tulley in the seeded catalog");
            mac.bondModelKey = "Char_nobody";
            mac.bondGlance = longGlance;
            GameManager gm = NewSeededGame(cat, "mac_tulley");
            BondRosterSpawner spawner = NewSpawner("BondRoster", Vector3.zero, 0f, null, "", true, 1.5f, BondRosterSpawner.DefaultOffset, false);
            Assert.AreEqual(1, spawner.RefreshNow(), "unknown model key: the bond NPC still spawns (fallback)");
            GameObject child = Child(spawner, "bridie_okane");
            Assert.IsNotNull(child, "child Bond_bridie_okane");
            NpcCharacterPresenter presenter = child.GetComponent<NpcCharacterPresenter>();
            Assert.AreEqual("Char_nobody", presenter.CustomModelKey, "presenter keeps the requested key");
            Assert.AreEqual(0f, presenter.CustomHeight, "no manifest height for an unknown model -> 0 (default sizing)");
            ProceduralCharacter pc = presenter.Character;
            Assert.IsNotNull(pc, "fallback character built");
            Assert.IsFalse(pc.UsesModel, "Char_nobody is not imported -> procedural Customer fallback");
            Assert.AreEqual("Char_nobody", pc.ModelKey, "character reports the requested key");
            Assert.AreEqual("Bridie O'Kane", pc.DisplayName, "fallback keeps the bond name");
            Assert.AreEqual(2, pc.Renderers.Length, "fallback = procedural body + head (2 renderers)");
            Assert.That(pc.Height, Is.EqualTo(CharacterPresets.CustomerDefaultHeight).Within(1e-3f), "fallback height = Customer default 1.76");
            Assert.AreEqual("Bridie O'Kane", pc.gameObject.GetComponentsInChildren<CharacterNameplate>(true)[0].DisplayText, "fallback nameplate");
            WorldTitleTag tag = child.GetComponent<WorldTitleTag>();
            Assert.AreEqual("Bridie O'Kane", tag.Title, "tag title");
            Assert.AreEqual(fitted, tag.Subtitle, "long glance fitted in the tag subtitle");
            Assert.LessOrEqual(tag.Subtitle.Length, 44, "tag subtitle within the 44-char cap");
            Assert.AreEqual(gm.State.player.characterId, "mac_tulley", "the spawner never writes player state");
        }
    }
}
#endif
