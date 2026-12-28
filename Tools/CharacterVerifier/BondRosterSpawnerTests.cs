// T-14 "bond NPC spawner": BondRosterSpawner + the NpcCharacterPresenter fixed-model mode.
// Pure ResolveBond over the REAL seeded character assets (Assets/_Project/Data/Core/PlayableCharacters/*.asset
// + Cities/*.asset, parsed as text), presenter model-key builds against Resources stubs shaped like the
// imported Char_* FBX (2 renderers, root Body + Head, manifest palette materials), spawner placement /
// reuse / despawn / state replace / throttled Update / unknown-model fallback / null GameManager.
// Runs the real BondRosterSpawner + NpcCharacterPresenter + CharacterAssembler + ProceduralCharacter +
// CharacterModelLibrary + WorldLabelFit + Core GameManager (gm.NewGame(characterId)) against UnityStubs.cs.
// EditMode does not run Awake/OnEnable/Update, so hooks are invoked via reflection like the mirror
// (Tools/CharacterVerifier/UnityEditMode/BondRosterSpawnerTests.cs == Assets/_Project/Tests/EditMode/).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using UnityEngine;
using Underlord.Core;
using Underlord.Gameplay;
using Underlord.Gameplay.Characters;
using Underlord.Gameplay.Characters.Nameplates;
using Underlord.Gameplay.WorldUI;

namespace Underlord.CharacterVerifier
{
    public class BondRosterSpawnerTests
    {
        private const string PlayablesDir = "Assets/_Project/Data/Core/PlayableCharacters";
        private const string CitiesDir = "Assets/_Project/Data/Core/Cities";
        private const string ManifestJsonRel = "Assets/_Project/Resources/Characters/character-models.json";
        private const string ManifestResource = "Characters/character-models";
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

        private static string _manifestText;
        private static WorldCatalog _seeded;
        private static bool _probed;

        private static string ManifestText
        {
            get
            {
                Probe();
                return _manifestText;
            }
        }

        private static WorldCatalog Seeded
        {
            get
            {
                Probe();
                return _seeded;
            }
        }

        private static void Probe()
        {
            if (_probed) return;
            _probed = true;
            string manifestPath = FindRepoFile(ManifestJsonRel);
            if (manifestPath != null) _manifestText = File.ReadAllText(manifestPath);
            string dir = FindRepoDir(PlayablesDir);
            if (dir != null)
            {
                _seeded = LoadSeededCatalog(FindRepoDir(CitiesDir), dir);
            }
            Console.WriteLine("  [bond spawner] manifest=" + (manifestPath ?? "(not found)") + " seeded="
                + (_seeded != null ? _seeded.playableCharacters.Count + " characters, " + _seeded.cities.Count + " cities, " + _seeded.bondCharacters.Count + " npc bonds" : "(not found)"));
        }

        // ---------------------------------------------------------------------------------------------
        //  seeded content: the real assets under Assets/_Project/Data/Core (text YAML, key: value lines)
        // ---------------------------------------------------------------------------------------------

        private static string FindRepoDir(string relativeDir)
        {
            string[] starts = { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };
            for (int s = 0; s < starts.Length; s++)
            {
                if (string.IsNullOrEmpty(starts[s])) continue;
                DirectoryInfo dir;
                try { dir = new DirectoryInfo(starts[s]); }
                catch (Exception) { continue; }
                for (int depth = 0; depth < 12 && dir != null; depth++)
                {
                    string direct = Path.Combine(dir.FullName, relativeDir.Replace('/', Path.DirectorySeparatorChar));
                    if (Directory.Exists(direct)) return direct;
                    string underGame = Path.Combine(dir.FullName, "game", relativeDir.Replace('/', Path.DirectorySeparatorChar));
                    if (Directory.Exists(underGame)) return underGame;
                    dir = dir.Parent;
                }
            }
            return null;
        }

        private static string FindRepoFile(string relativeFile)
        {
            string[] starts = { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };
            for (int s = 0; s < starts.Length; s++)
            {
                if (string.IsNullOrEmpty(starts[s])) continue;
                DirectoryInfo dir;
                try { dir = new DirectoryInfo(starts[s]); }
                catch (Exception) { continue; }
                for (int depth = 0; depth < 12 && dir != null; depth++)
                {
                    string direct = Path.Combine(dir.FullName, relativeFile.Replace('/', Path.DirectorySeparatorChar));
                    if (File.Exists(direct)) return direct;
                    string underGame = Path.Combine(dir.FullName, "game", relativeFile.Replace('/', Path.DirectorySeparatorChar));
                    if (File.Exists(underGame)) return underGame;
                    dir = dir.Parent;
                }
            }
            return null;
        }

        /// <summary>Reads the top-level "  field: value" lines of a Unity ScriptableObject YAML asset (first value wins).</summary>
        private static Dictionary<string, string> ReadAssetFields(string path)
        {
            Dictionary<string, string> fields = new Dictionary<string, string>(StringComparer.Ordinal);
            string[] lines = File.ReadAllLines(path);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (!line.StartsWith("  ", StringComparison.Ordinal)) continue;
                if (line.Length > 2 && line[2] == ' ') continue; // deeper indent (list items etc.)
                int colon = line.IndexOf(':', 2);
                if (colon <= 2) continue;
                string key = line.Substring(2, colon - 2).Trim();
                if (key.Length == 0 || fields.ContainsKey(key)) continue;
                string value = line.Substring(colon + 1).Trim();
                fields[key] = value;
            }
            return fields;
        }

        private static int FieldInt(Dictionary<string, string> f, string key)
        {
            string v;
            int n;
            return f.TryGetValue(key, out v) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out n) ? n : 0;
        }

        private static string Field(Dictionary<string, string> f, string key)
        {
            string v;
            return f.TryGetValue(key, out v) ? v : string.Empty;
        }

        private static WorldCatalog LoadSeededCatalog(string citiesDir, string playablesDir)
        {
            if (citiesDir == null || playablesDir == null) return null;
            WorldCatalog c = new WorldCatalog();
            string[] cityFiles = Directory.GetFiles(citiesDir, "*.asset");
            Array.Sort(cityFiles, StringComparer.Ordinal);
            for (int i = 0; i < cityFiles.Length; i++)
            {
                Dictionary<string, string> f = ReadAssetFields(cityFiles[i]);
                CityData city = new CityData();
                city.id = Field(f, "id");
                city.displayName = Field(f, "displayName");
                city.sceneName = Field(f, "sceneName");
                city.unlockLevel = FieldInt(f, "unlockLevel");
                if (city.id.Length > 0) c.cities.Add(city);
            }
            string[] files = Directory.GetFiles(playablesDir, "*.asset");
            Array.Sort(files, StringComparer.Ordinal);
            for (int i = 0; i < files.Length; i++)
            {
                Dictionary<string, string> f = ReadAssetFields(files[i]);
                PlayableCharacterData d = new PlayableCharacterData();
                d.id = Field(f, "id");
                if (d.id.Length == 0) continue;
                d.displayName = Field(f, "displayName");
                d.shortName = Field(f, "shortName");
                d.roleTag = Field(f, "roleTag");
                d.age = FieldInt(f, "age");
                d.pronoun = Field(f, "pronoun");
                d.familyId = Field(f, "familyId");
                d.familyDisplay = Field(f, "familyDisplay");
                d.startCityId = Field(f, "startCityId");
                d.tier = FieldInt(f, "tier");
                d.boonId = Field(f, "boonId");
                d.boonName = Field(f, "boonName");
                d.bondName = Field(f, "bondName");
                d.bondCityId = Field(f, "bondCityId");
                d.bondId = Field(f, "bondId");
                d.bondIsPlayable = Field(f, "bondIsPlayable") == "1";
                d.bondDisplayName = Field(f, "bondDisplayName");
                d.bondModelKey = Field(f, "bondModelKey");
                d.bondGlance = Field(f, "bondGlance");
                d.modelKey = Field(f, "modelKey");
                c.playableCharacters.Add(d);
            }
            // same derivation as GameDatabaseAsset.BuildCatalog: the 16 NPC bonds (playable cross-links stay in playableCharacters)
            for (int i = 0; i < c.playableCharacters.Count; i++)
            {
                PlayableCharacterData main = c.playableCharacters[i];
                if (main == null || main.bondIsPlayable || string.IsNullOrEmpty(main.bondId)) continue;
                BondCharacterData bond = new BondCharacterData();
                bond.id = main.bondId;
                bond.displayName = string.IsNullOrEmpty(main.bondDisplayName) ? (main.bondName ?? "") : main.bondDisplayName;
                bond.cityId = main.bondCityId ?? "";
                bond.glance = main.bondGlance ?? "";
                bond.modelKey = main.bondModelKey ?? "";
                bond.ownedBy = main.id ?? "";
                c.bondCharacters.Add(bond);
            }
            return c;
        }

        // ---------------------------------------------------------------------------------------------
        //  harness helpers
        // ---------------------------------------------------------------------------------------------

        private static void Reset(bool registerManifest = true)
        {
            GameEvents.Reset();
            InstanceProperty.SetValue(null, null);
            Resources.Clear();
            CharacterModelLibrary.ResetCache();
            CharacterMaterials.ClearCache();
            LieutenantVisualLibrary.ResetCache();
            NemesisVisualLibrary.ResetCache();
            NameplateAttacher.Calls.Clear();
            Debug.Logs.Clear();
            Debug.Warnings.Clear();
            if (registerManifest && ManifestText != null) Resources.Register(ManifestResource, new TextAsset(ManifestText));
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

        /// <summary>Fake imported Char_* FBX (same shape as the real ones): root "&lt;key&gt;" Body + "Head" child, 2 renderers, manifest palette materials.</summary>
        private static GameObject MakeStaticModel(string key)
        {
            string prefix = "M_" + key + "_";
            string[] roles = Models.Loaded ? Models.RolesOf(key) : new string[0];
            if (roles == null || roles.Length == 0) roles = new[] { "skin", "top", "topAccent", "hair", "mouth", "shoes" };
            int bodyCount = Math.Min(4, roles.Length);
            List<string> body = new List<string>();
            for (int i = 0; i < bodyCount; i++) body.Add(prefix + roles[i]);
            List<string> head = new List<string>();
            for (int i = bodyCount; i < roles.Length; i++) head.Add(prefix + roles[i]);
            if (head.Count == 0) head.Add(prefix + "skin");

            GameObject root = new GameObject(key);
            root.AddComponent<MeshRenderer>().sharedMaterials = Mats(body.ToArray());
            GameObject headGo = new GameObject("Head");
            headGo.transform.SetParent(root.transform, false);
            headGo.transform.localPosition = new Vector3(0f, 1.50f, 0f);
            headGo.AddComponent<MeshRenderer>().sharedMaterials = Mats(head.ToArray());
            return root;
        }

        private static void RegisterModel(string key)
        {
            Resources.Register("Characters/" + key, MakeStaticModel(key));
        }

        private static void RegisterBondModels(params string[] keys)
        {
            for (int i = 0; i < keys.Length; i++) RegisterModel(keys[i]);
            CharacterModelLibrary.ResetCache();
        }

        private static WorldState StateFor(string characterId, string cityId)
        {
            WorldState s = new WorldState();
            s.player = new PlayerProgress();
            s.player.characterId = characterId;
            s.player.currentCityId = cityId;
            return s;
        }

        private static GameManager NewSeededGame(string characterId)
        {
            WorldCatalog catalog = Seeded;
            Check.NotNull(catalog, "seeded catalog (Assets/_Project/Data/Core/PlayableCharacters)");
            GameManager gm = new GameManager(new BalanceConfig { startingCityId = Ashford }, catalog);
            if (characterId == null) gm.NewGame();
            else gm.NewGame(characterId);
            InstanceProperty.SetValue(null, gm);
            return gm;
        }

        private static BondRosterSpawner NewSpawner(string name, Vector3 position, float yawDeg, Transform anchor = null,
            string cityOverride = "", bool followGameClock = true, float refreshSeconds = 1.5f, float spacing = BondRosterSpawner.DefaultOffset)
        {
            GameObject go = new GameObject(name);
            go.transform.position = position;
            go.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            go.SetActive(false);
            BondRosterSpawner spawner = go.AddComponent<BondRosterSpawner>();
            spawner.Configure(anchor, cityOverride, followGameClock, refreshSeconds, spacing);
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
        private void ResolveBond_RealSeededCatalog_All20Mains_OnlyInBondCity()
        {
            Reset();
            WorldCatalog cat = Seeded;
            Check.NotNull(cat, "seeded catalog parsed from Assets/_Project/Data/Core");
            Check.Equal(8, cat.cities.Count, "8 seeded cities");
            Check.Equal(20, cat.playableCharacters.Count, "20 seeded playable characters");
            Check.Equal(16, cat.bondCharacters.Count, "16 seeded NPC bond characters (the 4 cross-links are playables)");

            // spot checks from the dispatch / seed data
            BondSpawnInfo mac = BondRosterSpawner.ResolveBond(cat, StateFor("mac_tulley", Ashford), Ashford);
            Check.NotNull(mac, "mac_tulley in ashford resolves");
            Check.Equal("mac_tulley", mac.CharacterId, "mac: owning main");
            Check.Equal("bridie_okane", mac.BondId, "mac -> bridie_okane");
            Check.Equal("Bridie O'Kane", mac.DisplayName, "mac bond display name");
            Check.Equal("ashford", mac.CityId, "mac bond city");
            Check.Equal("Char_bridie_okane", mac.ModelKey, "mac bond model key (playable cross-link)");
            Check.True(mac.IsPlayable, "Bridie O'Kane is a playable cross-link");
            Check.Equal("She knows the raid that took him", mac.Glance, "mac bond glance");

            BondSpawnInfo bridie = BondRosterSpawner.ResolveBond(cat, StateFor("bridie_okane", Ashford), Ashford);
            Check.NotNull(bridie, "bridie_okane in ashford resolves");
            Check.Equal("griff_doyle", bridie.BondId, "bridie -> griff_doyle");
            Check.Equal("Griff Doyle", bridie.DisplayName, "bridie bond display name");
            Check.Equal("Char_griff_doyle", bridie.ModelKey, "griff model key");
            Check.False(bridie.IsPlayable, "Griff Doyle is an NPC bond");
            Check.Equal("The cousin who really runs her still", bridie.Glance, "griff glance");
            Check.Equal(null, BondRosterSpawner.ResolveBond(cat, StateFor("bridie_okane", Ashford), Caldera), "bridie's bond is not in caldera");

            // dash_beaumont starts in city_b, his bond Connie Duchamp (playable) lives in caldera
            Check.Equal(null, BondRosterSpawner.ResolveBond(cat, StateFor("dash_beaumont", CityB), CityB), "dash: no bond NPC in his start city (city_b)");
            BondSpawnInfo dash = BondRosterSpawner.ResolveBond(cat, StateFor("dash_beaumont", Caldera), Caldera);
            Check.NotNull(dash, "dash in caldera resolves");
            Check.Equal("connie_duchamp", dash.BondId, "dash -> connie_duchamp");
            Check.Equal("Connie Duchamp", dash.DisplayName, "connie display name");
            Check.Equal("Char_connie_duchamp", dash.ModelKey, "connie model key");
            Check.True(dash.IsPlayable, "Connie Duchamp is a playable cross-link");
            Check.Equal("The cage boss who reads his numbers", dash.Glance, "connie glance");

            // simone <-> desmond in st_jude (both playable cross-links)
            BondSpawnInfo simone = BondRosterSpawner.ResolveBond(cat, StateFor("simone_beaumont", StJude), StJude);
            BondSpawnInfo desmond = BondRosterSpawner.ResolveBond(cat, StateFor("desmond_okane", StJude), StJude);
            Check.NotNull(simone, "simone in st_jude resolves");
            Check.NotNull(desmond, "desmond in st_jude resolves");
            Check.Equal("desmond_okane", simone.BondId, "simone -> desmond_okane");
            Check.Equal("Char_desmond_okane", simone.ModelKey, "simone bond model key");
            Check.True(simone.IsPlayable, "desmond is a playable cross-link");
            Check.Equal("simone_beaumont", desmond.BondId, "desmond -> simone_beaumont");
            Check.Equal("Char_simone_beaumont", desmond.ModelKey, "desmond bond model key");
            Check.True(desmond.IsPlayable, "simone is a playable cross-link");
            Check.Equal(null, BondRosterSpawner.ResolveBond(cat, StateFor("simone_beaumont", StJude), Ashford), "simone's bond is not in ashford");
            Check.Equal(null, BondRosterSpawner.ResolveBond(cat, StateFor("simone_beaumont", Ashford), Ashford), "simone in ashford: bond city is st_jude -> nothing");

            // New York characters: their bond only in new_york
            Check.Equal(null, BondRosterSpawner.ResolveBond(cat, StateFor("mo_baptiste", NewYork), Ashford), "mo: nothing in ashford");
            BondSpawnInfo mo = BondRosterSpawner.ResolveBond(cat, StateFor("mo_baptiste", NewYork), NewYork);
            Check.NotNull(mo, "mo in new_york resolves");
            Check.Equal("mel_osei", mo.BondId, "mo -> mel_osei");
            Check.Equal("Mel Osei", mo.DisplayName, "mel display name");
            Check.False(mo.IsPlayable, "Mel Osei is an NPC bond");
            Check.Equal("The garden lawyer", mo.Glance, "mel glance");

            // legacy run / unknown character / missing inputs -> null
            Check.Equal(null, BondRosterSpawner.ResolveBond(cat, StateFor("", Ashford), Ashford), "legacy run (no characterId) -> null");
            Check.Equal(null, BondRosterSpawner.ResolveBond(cat, StateFor("nobody", Ashford), Ashford), "unknown character -> null");
            Check.Equal(null, BondRosterSpawner.ResolveBond(cat, StateFor("mac_tulley", Ashford), ""), "empty city -> null");
            Check.Equal(null, BondRosterSpawner.ResolveBond(cat, StateFor("mac_tulley", Ashford), null), "null city -> null");
            Check.Equal(null, BondRosterSpawner.ResolveBond(null, StateFor("mac_tulley", Ashford), Ashford), "null catalog -> null");
            Check.Equal(null, BondRosterSpawner.ResolveBond(cat, null, Ashford), "null state -> null");
            WorldState noPlayer = new WorldState();
            noPlayer.player = null;
            Check.Equal(null, BondRosterSpawner.ResolveBond(cat, noPlayer, Ashford), "null player -> null");

            // all 20 mains: bond resolves in the bond city only; ids / keys / names / playable flags / glances
            int playableBonds = 0;
            HashSet<string> bondIds = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> modelKeys = new HashSet<string>(StringComparer.Ordinal);
            int inStartCity = 0;
            for (int i = 0; i < cat.playableCharacters.Count; i++)
            {
                PlayableCharacterData main = cat.playableCharacters[i];
                BondSpawnInfo info = BondRosterSpawner.ResolveBond(cat, StateFor(main.id, main.bondCityId), main.bondCityId);
                Check.NotNull(info, main.id + " resolves in its bond city " + main.bondCityId);
                Check.Equal(main.id, info.CharacterId, main.id + ": CharacterId");
                Check.Equal(main.bondId, info.BondId, main.id + ": BondId");
                Check.Equal(main.bondDisplayName, info.DisplayName, main.id + ": DisplayName");
                Check.Equal(main.bondCityId, info.CityId, main.id + ": CityId");
                Check.Equal(main.bondModelKey, info.ModelKey, main.id + ": ModelKey");
                Check.Equal("Char_" + main.bondId, info.ModelKey, main.id + ": ModelKey == Char_<bondId>");
                Check.Equal(main.bondIsPlayable, info.IsPlayable, main.id + ": IsPlayable");
                Check.Equal(main.bondGlance, info.Glance, main.id + ": Glance");
                if (info.IsPlayable) playableBonds++;
                bondIds.Add(info.BondId);
                modelKeys.Add(info.ModelKey);
                if (main.startCityId == main.bondCityId) inStartCity++;
                string otherCity = main.bondCityId == Ashford ? CityB : Ashford;
                Check.Equal(null, BondRosterSpawner.ResolveBond(cat, StateFor(main.id, main.bondCityId), otherCity), main.id + ": no bond NPC in " + otherCity);

                bool exists = Models.Loaded && Models.Has(info.ModelKey);
                Check.True(exists, info.ModelKey + " exists in character-models.json (44-key manifest)");
                Check.Equal(0, Models.PartNames(info.ModelKey).Length, info.ModelKey + ": static 2-renderer model (no limb parts)");

                string subtitle = BondRosterSpawner.SubtitleFor(info.Glance);
                Check.True(subtitle.StartsWith(BondRosterSpawner.SubtitlePrefix, StringComparison.Ordinal), main.id + ": subtitle starts with 'Bond · ' (" + subtitle + ")");
                Check.True(subtitle.Length <= WorldLabelFit.SubtitleMaxChars, main.id + ": subtitle fits the 44-char label cap (" + subtitle.Length + ")");
            }
            Check.Equal(4, playableBonds, "4 playable cross-link bonds (Bridie, Connie, Desmond, Simone)");
            Check.Equal(20, bondIds.Count, "20 distinct bond ids across the 20 mains");
            Check.Equal(20, modelKeys.Count, "20 distinct bond model keys");
            Check.Equal(19, inStartCity, "19 of 20 bonds live in their main's start city (dash's bond is in caldera, he starts in city_b)");
            Console.WriteLine("  [bond spawner] resolved 20 mains -> 20 bonds (4 playable cross-links, 19 in the start city); 16 NPC bonds in catalog.bondCharacters");
        }

        // ---------------------------------------------------------------------------------------------
        //  2. NpcCharacterPresenter fixed-model mode (ConfigureCustomModel / BuildCustomModelRecipe)
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void Presenter_CustomModelKey_BuildsFixedStaticModel_Height_Name_Fallback()
        {
            Reset();
            RegisterBondModels("Char_griff_doyle", "Char_bridie_okane");

            // pure recipe builder
            CharacterRecipe recipe = NpcCharacterPresenter.BuildCustomModelRecipe("Char_griff_doyle", "Griff Doyle", 1.75f);
            Check.NotNull(recipe, "BuildCustomModelRecipe returns a recipe");
            Check.Equal("Char_griff_doyle", recipe.ModelKey, "recipe.ModelKey = the fixed key");
            Check.Equal("Griff Doyle", recipe.DisplayName, "recipe.DisplayName = the display name");
            Check.Equal(CharacterArchetype.Customer, recipe.Archetype, "base recipe = Customer (procedural fallback)");
            Check.InRange(recipe.Height, 1.749f, 1.751f, "recipe.Height = 1.75 m");
            Check.Equal(CharacterPresets.HeightScaleFor(1.75f), recipe.HeightScale, "HeightScale = HeightScaleFor(1.75)");
            Check.Equal("Char_griff_doyle", CharacterModelLibrary.ModelKeyFor(recipe), "ModelKeyFor returns the fixed key verbatim");
            Check.Equal(null, NpcCharacterPresenter.BuildCustomModelRecipe("", "X", 1.7f), "blank key -> null");
            Check.Equal(null, NpcCharacterPresenter.BuildCustomModelRecipe("   ", "X", 1.7f), "whitespace key -> null");
            Check.Equal(null, NpcCharacterPresenter.BuildCustomModelRecipe(null, "X", 1.7f), "null key -> null");
            CharacterRecipe noHeight = NpcCharacterPresenter.BuildCustomModelRecipe(" Char_bridie_okane ", "", 0f);
            Check.NotNull(noHeight, "key is trimmed, blank name / zero height allowed");
            Check.Equal("Char_bridie_okane", noHeight.ModelKey, "key trimmed");
            Check.InRange(noHeight.Height, CharacterPresets.CustomerDefaultHeight - 0.001f, CharacterPresets.CustomerDefaultHeight + 0.001f, "height 0 -> Customer default 1.76 m");
            Check.False(string.IsNullOrEmpty(noHeight.DisplayName), "blank name keeps the generated Customer name");
            Check.InRange(NpcCharacterPresenter.BuildCustomModelRecipe("Char_x", "X", 0.4f).Height, NpcCharacterPresenter.CustomMinHeight - 0.001f, NpcCharacterPresenter.CustomMinHeight + 0.001f, "height clamps up to 1.50");
            Check.InRange(NpcCharacterPresenter.BuildCustomModelRecipe("Char_x", "X", 3.5f).Height, NpcCharacterPresenter.CustomMaxHeight - 0.001f, NpcCharacterPresenter.CustomMaxHeight + 0.001f, "height clamps down to 1.95");

            // presenter: ConfigureCustomModel on an inactive root, then EnsureCharacter (the Awake path in play mode)
            GameObject root = new GameObject("Bond_griff_doyle");
            root.SetActive(false);
            NpcCharacterPresenter presenter = root.AddComponent<NpcCharacterPresenter>();
            Check.False(presenter.UseCustomModel, "default presenter is not in fixed-model mode");
            bool available = presenter.ConfigureCustomModel("Char_griff_doyle", "Griff Doyle", 1.75f);
            Check.True(available, "ConfigureCustomModel returns true when the model is loaded");
            Check.True(presenter.UseCustomModel, "UseCustomModel on");
            Check.False(presenter.UseCustomRecipe, "UseCustomRecipe stays off (fixed-model mode is its own mode)");
            Check.Equal("Char_griff_doyle", presenter.CustomModelKey, "CustomModelKey");
            Check.Equal("Griff Doyle", presenter.CustomDisplayName, "CustomDisplayName");
            Check.InRange(presenter.CustomHeight, 1.749f, 1.751f, "CustomHeight 1.75");
            CharacterRecipe built = presenter.BuildRecipe();
            Check.Equal("Char_griff_doyle", built.ModelKey, "BuildRecipe -> fixed model recipe");

            ProceduralCharacter pc = presenter.EnsureCharacter();
            Check.NotNull(pc, "EnsureCharacter built the character without Awake");
            Check.True(ReferenceEquals(pc, presenter.EnsureCharacter()), "EnsureCharacter is idempotent (same character)");
            Check.False(pc.IsPlayer, "a bond NPC is not the player");
            Check.True(pc.UsesModel, "model path (Resources/Characters/Char_griff_doyle)");
            Check.Equal("Char_griff_doyle", pc.ModelKey, "character model key");
            Check.Equal("Griff Doyle", pc.DisplayName, "character DisplayName = bond name");
            Check.Equal("Character_Customer_Griff Doyle", pc.gameObject.name, "body root name");
            Check.InRange(pc.Height, 1.749f, 1.751f, "character height 1.75 m (capsule / HeadAnchor sizing)");
            Check.Equal(2, pc.Renderers.Length, "2 renderers (root Body + Head) — static bond model");
            Check.Equal(null, pc.gameObject.GetComponent<CharacterWalkAnimator>(), "no walk animator on the static bond model");
            Transform model = pc.transform.Find(CharacterModelLibrary.ModelObjectName);
            Check.NotNull(model, "Model wrapper child");
            Check.InRange(model.localScale.x, 0.999f, 1.001f, "Char_* models render at scale 1 (DefaultHeight 0 -> natural height)");
            CapsuleCollider capsule = pc.gameObject.GetComponent<CapsuleCollider>();
            Check.NotNull(capsule, "body keeps the default CapsuleCollider from CharacterAssembler.Spawn");
            Check.InRange(capsule.height, 1.749f, 1.751f, "capsule height = bond height 1.75");
            CharacterNameplate[] plates = pc.gameObject.GetComponentsInChildren<CharacterNameplate>(true);
            Check.Equal(1, plates.Length, "one nameplate on the bond NPC");
            Check.Equal("Griff Doyle", plates[0].DisplayText, "nameplate text = bond display name");
            Check.Equal(1, NameplateAttacher.Calls.Count, "one nameplate attach");

            // the spawner pattern: inactive root -> ConfigureCustomModel -> SetActive(true) -> Awake builds ONCE with the model
            int attachesBeforeLive = NameplateAttacher.Calls.Count;
            GameObject live = new GameObject("Bond_bridie_okane");
            live.SetActive(false);
            NpcCharacterPresenter liveP = live.AddComponent<NpcCharacterPresenter>();
            Check.False(liveP.ConfigureCustomModel("Char_bridie_okane", "Bridie O'Kane", 1.67f) == false, "known model -> ConfigureCustomModel true");
            live.SetActive(true); // Awake -> EnsureCharacter (builds the fixed model, not the default Darlene preset)
            ProceduralCharacter livePc = liveP.EnsureCharacter();
            Check.NotNull(livePc, "character after activation (Awake -> EnsureCharacter)");
            Check.Equal("Char_bridie_okane", livePc.ModelKey, "Awake built the fixed model key");
            Check.True(livePc.UsesModel, "uses the model");
            Check.Equal("Bridie O'Kane", livePc.DisplayName, "Awake picked the bond name");
            Check.Equal("Bridie O'Kane", livePc.gameObject.GetComponentsInChildren<CharacterNameplate>(true)[0].DisplayText, "nameplate = bond name (not the preset Darlene)");
            Check.Equal(attachesBeforeLive + 1, NameplateAttacher.Calls.Count, "one nameplate attach for the activated fixed-model presenter (no preset Darlene body was built)");

            // unknown model key: ConfigureCustomModel returns false, EnsureCharacter still builds (procedural fallback)
            GameObject unknown = new GameObject("Bond_nobody");
            unknown.SetActive(false);
            NpcCharacterPresenter unknownP = unknown.AddComponent<NpcCharacterPresenter>();
            Check.False(unknownP.ConfigureCustomModel("Char_nobody", "Nobody Bond", 1.70f), "unknown model -> ConfigureCustomModel false");
            Check.True(unknownP.UseCustomModel, "still fixed-model mode (the key is set)");
            ProceduralCharacter fallback = unknownP.EnsureCharacter();
            Check.NotNull(fallback, "missing model still builds (no throw)");
            Check.False(fallback.UsesModel, "falls back to the procedural Customer body");
            Check.Equal("Char_nobody", fallback.ModelKey, "character still reports the requested key");
            Check.Equal("Nobody Bond", fallback.DisplayName, "fallback keeps the name");
            Check.Equal(2, fallback.Renderers.Length, "procedural fallback = body + head (2 renderers)");
            Check.Equal("Nobody Bond", fallback.gameObject.GetComponentsInChildren<CharacterNameplate>(true)[0].DisplayText, "fallback nameplate");

            // mode switches: blank key clears, Configure (preset) / ConfigureCustom (seeded recipe) clear the fixed key
            GameObject modes = new GameObject("Modes");
            modes.SetActive(false);
            NpcCharacterPresenter mp = modes.AddComponent<NpcCharacterPresenter>();
            Check.False(mp.ConfigureCustomModel("", "X"), "blank key -> false");
            Check.False(mp.UseCustomModel, "blank key -> fixed-model mode off");
            mp.ConfigureCustomModel("Char_griff_doyle", "Griff Doyle", 1.75f);
            mp.ConfigureCustom(CharacterArchetype.Customer, 5, "Recruit", 1.70f);
            Check.False(mp.UseCustomModel, "ConfigureCustom switches back to the seeded custom recipe");
            Check.True(mp.UseCustomRecipe, "UseCustomRecipe on");
            Check.Equal("Recruit", mp.CustomDisplayName, "seeded recipe name");
            Check.Equal("", mp.BuildRecipe().ModelKey, "seeded recipe -> Customer model by seed parity, no fixed model key");
            mp.ConfigureCustomModel("Char_griff_doyle", "Griff Doyle", 1.75f);
            Check.Equal(CharacterArchetype.Customer, mp.CustomArchetype, "fixed-model recipe builds on a Customer base");
            mp.Configure(NpcCharacterPreset.Randy);
            Check.False(mp.UseCustomModel, "Configure(preset) clears the fixed model key");
            Check.False(mp.UseCustomRecipe, "Configure(preset) clears custom-recipe mode");
            Check.Equal(NpcCharacterPreset.Randy, mp.Preset, "preset Randy");

            // root already carries a ProceduralCharacter: Init / Rebuild with the fixed-model recipe
            GameObject withRoot = new GameObject("RootChar");
            withRoot.SetActive(false);
            ProceduralCharacter rootPc = withRoot.AddComponent<ProceduralCharacter>();
            NpcCharacterPresenter rootPresenter = withRoot.AddComponent<NpcCharacterPresenter>();
            rootPresenter.ConfigureCustomModel("Char_bridie_okane", "Bridie O'Kane", 1.67f);
            ProceduralCharacter got = rootPresenter.EnsureCharacter();
            Check.True(ReferenceEquals(rootPc, got), "on-root presenter returns the root ProceduralCharacter");
            Check.Equal("Char_bridie_okane", got.ModelKey, "on-root character built with the fixed model key");
            Check.True(got.UsesModel, "on-root character uses the model");
            Check.Equal("Bridie O'Kane", got.DisplayName, "on-root display name");
        }

        // ---------------------------------------------------------------------------------------------
        //  3. spawner: spawn in the bond city, slot placement, reuse, reposition, swap on a new character
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void Spawner_SpawnsBondNpc_InBondCity_PlacesReusesAndSwaps()
        {
            Reset();
            RegisterBondModels("Char_bridie_okane", "Char_griff_doyle", "Char_abel_teller");
            GameManager gm = NewSeededGame("mac_tulley");
            Check.Equal("mac_tulley", gm.State.player.characterId, "real Core flow: NewGame(mac_tulley)");
            Check.Equal(Ashford, gm.State.player.currentCityId, "mac starts in ashford");

            Vector3 pos = new Vector3(10f, 0.1f, 20f);
            BondRosterSpawner spawner = NewSpawner("BondRoster", pos, 90f); // yaw 90 -> right = -Z
            GameObject root = spawner.gameObject;
            root.SetActive(true);
            Invoke(OnEnableMethod, spawner); // OnEnable: subscribes to OnStateReplaced + refreshes (EditMode/harness never call OnEnable)

            Check.Equal(1, spawner.RefreshNow(), "mac_tulley in ashford -> the bond NPC is spawned");
            Check.Equal(1, spawner.SpawnedCount, "SpawnedCount 1");
            Check.Equal("bridie_okane", spawner.CurrentBondId, "CurrentBondId");
            Check.Equal("mac_tulley", spawner.CurrentCharacterId, "CurrentCharacterId");
            Check.True(ReferenceEquals(root.transform, spawner.Anchor), "anchor defaults to own transform");
            Check.Equal(1, ChildCount(spawner), "one child under the anchor");

            GameObject child = Child(spawner, "bridie_okane");
            Check.NotNull(child, "child Bond_bridie_okane");
            Check.True(ReferenceEquals(child.transform.parent, root.transform), "child parented to the anchor");
            Vector3 right = root.transform.right;
            Vector3 expected = pos + right * BondRosterSpawner.DefaultOffset;
            Check.InRange(expected.x, pos.x - 1e-4f, pos.x + 1e-4f, "yaw 90: right has no x");
            Check.InRange(expected.z, pos.z - 1.4001f, pos.z - 1.3999f, "1.4 m right of the anchor (yaw 90 -> -Z)");
            Check.InRange(child.transform.position.x, expected.x - 1e-3f, expected.x + 1e-3f, "child slot x = anchor + right * 1.4");
            Check.InRange(child.transform.position.z, expected.z - 1e-3f, expected.z + 1e-3f, "child slot z = anchor + right * 1.4");
            Check.InRange(child.transform.position.y, pos.y - 1e-4f, pos.y + 1e-4f, "child keeps the anchor height");
            Check.InRange(child.transform.rotation.eulerY, 90f - 0.01f, 90f + 0.01f, "child faces the anchor yaw (90)");
            Check.InRange(BondRosterSpawner.SlotPosition(root.transform, 1.4f).z, pos.z - 1.4001f, pos.z - 1.3999f, "SlotPosition helper == anchor + right * spacing");

            // presenter in fixed-model mode on the real Char_bridie_okane model
            NpcCharacterPresenter presenter = child.GetComponent<NpcCharacterPresenter>();
            Check.NotNull(presenter, "NpcCharacterPresenter on the child");
            Check.True(presenter.UseCustomModel, "presenter fixed-model mode");
            Check.False(presenter.UseCustomRecipe, "not the seeded custom-recipe mode");
            Check.Equal("Char_bridie_okane", presenter.CustomModelKey, "presenter model key");
            Check.Equal("Bridie O'Kane", presenter.CustomDisplayName, "presenter display name");
            Check.InRange(presenter.CustomHeight, 1.669f, 1.671f, "presenter height = manifest height 1.67 (Char_bridie_okane)");
            ProceduralCharacter pc = presenter.Character;
            Check.NotNull(pc, "character built by the spawner (EnsureCharacter, no Awake needed)");
            Check.False(pc.IsPlayer, "the bond NPC is not the player");
            Check.True(pc.UsesModel, "uses the Char_bridie_okane model");
            Check.Equal("Char_bridie_okane", pc.ModelKey, "character model key");
            Check.Equal("Bridie O'Kane", pc.DisplayName, "character name");
            Check.Equal(2, pc.Renderers.Length, "2 renderers (root Body + Head)");
            Check.Equal(null, pc.gameObject.GetComponent<CharacterWalkAnimator>(), "static: no walk animator");
            Check.InRange(pc.Height, 1.669f, 1.671f, "character height = manifest 1.67");
            CharacterNameplate[] plates = pc.gameObject.GetComponentsInChildren<CharacterNameplate>(true);
            Check.Equal(1, plates.Length, "one nameplate");
            Check.Equal("Bridie O'Kane", plates[0].DisplayText, "nameplate shows the bond name");
            WorldTitleTag tag = child.GetComponent<WorldTitleTag>();
            Check.NotNull(tag, "WorldTitleTag on the child");
            Check.Equal("Bridie O'Kane", tag.Title, "tag title = bond name");
            Check.Equal("Bond \u00B7 She knows the raid that took him", tag.Subtitle, "tag subtitle = 'Bond · <glance>' (fits in 44)");
            Check.Equal(null, child.GetComponent<Collider>(), "the child root (what gameplay code finds) has no collider");

            // idempotent refresh: same child, same character, no second nameplate attach
            int attaches = NameplateAttacher.Calls.Count;
            Check.Equal(1, spawner.RefreshNow(), "second RefreshNow -> still 1");
            Check.True(ReferenceEquals(child, Child(spawner, "bridie_okane")), "child reused (same GameObject)");
            Check.True(ReferenceEquals(pc, child.GetComponent<NpcCharacterPresenter>().Character), "character reused (not rebuilt)");
            Check.Equal(attaches, NameplateAttacher.Calls.Count, "no extra nameplate attach on refresh");
            Check.Equal(1, ChildCount(spawner), "still one child");

            // moving the anchor repositions the reused child
            Vector3 moved = new Vector3(-4f, 0f, 6f);
            root.transform.position = moved;
            Check.Equal(1, spawner.RefreshNow(), "after moving the anchor -> still 1");
            Check.True(ReferenceEquals(child, Child(spawner, "bridie_okane")), "same child instance after the anchor move");
            Vector3 expectedMoved = moved + root.transform.right * BondRosterSpawner.DefaultOffset;
            Check.InRange(child.transform.position.x, expectedMoved.x - 1e-3f, expectedMoved.x + 1e-3f, "child followed the anchor (x)");
            Check.InRange(child.transform.position.z, expectedMoved.z - 1e-3f, expectedMoved.z + 1e-3f, "child followed the anchor (z)");

            // state replaced via NewGame(bridie_okane): OnStateReplaced -> old bond despawned, her bond (Griff) spawned
            gm.NewGame("bridie_okane");
            Check.Equal(1, spawner.SpawnedCount, "NewGame(bridie_okane) -> OnStateReplaced -> refreshed");
            Check.Equal("griff_doyle", spawner.CurrentBondId, "bridie_okane's bond is Griff Doyle");
            Check.Equal("bridie_okane", spawner.CurrentCharacterId, "owning main = bridie_okane");
            Check.Equal(null, Child(spawner, "bridie_okane"), "previous bond child despawned");
            GameObject griff = Child(spawner, "griff_doyle");
            Check.NotNull(griff, "child Bond_griff_doyle");
            NpcCharacterPresenter griffP = griff.GetComponent<NpcCharacterPresenter>();
            Check.Equal("Char_griff_doyle", griffP.CustomModelKey, "Griff model key");
            Check.InRange(griffP.CustomHeight, 1.749f, 1.751f, "Griff manifest height 1.75");
            Check.Equal("Griff Doyle", griffP.Character.DisplayName, "Griff display name");
            Check.Equal("Char_griff_doyle", griffP.Character.ModelKey, "Griff model");
            Check.False(griffP.Character.IsPlayer, "decorative NPC");
            Check.Equal("Bond \u00B7 The cousin who really runs her still", griff.GetComponent<WorldTitleTag>().Subtitle, "Griff subtitle");
            Check.Equal("Griff Doyle", griffP.Character.gameObject.GetComponentsInChildren<CharacterNameplate>(true)[0].DisplayText, "Griff nameplate");

            // explicit anchor override: position / yaw come from the anchor, not from the component's own transform
            GameObject anchorGo = new GameObject("Anchor");
            anchorGo.transform.position = new Vector3(5f, 0f, -1f);
            anchorGo.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
            BondRosterSpawner over = NewSpawner("Roster2", new Vector3(99f, 0f, 99f), 45f, anchorGo.transform, "", true, 1.5f, 1.0f);
            over.gameObject.SetActive(true);
            Check.Equal(1, over.RefreshNow(), "anchor override spawner -> 1");
            GameObject g2 = Child(over, "griff_doyle");
            Check.NotNull(g2, "child under the anchor override");
            Check.True(ReferenceEquals(g2.transform.parent, anchorGo.transform), "parented to the override anchor");
            Check.InRange(g2.transform.position.x, 5f + 1.0f - 1e-3f, 5f + 1.0f + 1e-3f, "anchor override position + right * spacing (x = 6)");
            Check.InRange(g2.transform.position.z, -1f - 1e-3f, -1f + 1e-3f, "anchor override position (z = -1)");
            Check.InRange(g2.transform.rotation.eulerY, -0.01f, 0.01f, "child faces the anchor yaw (0), not the component yaw (45)");
            InstanceProperty.SetValue(null, null);
            GameEvents.Reset();
        }

        // ---------------------------------------------------------------------------------------------
        //  4. only the bond's own city; playable cross-links are still the same decorative NPC; overrides
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void Spawner_OnlyBondCity_CrossLinkIsDecorative_AndCityOverride()
        {
            Reset();
            RegisterBondModels("Char_connie_duchamp", "Char_mel_osei", "Char_desmond_okane", "Char_simone_beaumont", "Char_sylvie_marchand");
            GameManager gm = NewSeededGame("dash_beaumont"); // starts in city_b (Red Mesa), bond Connie Duchamp in caldera
            Check.Equal(CityB, gm.State.player.currentCityId, "dash starts in city_b");

            BondRosterSpawner spawner = NewSpawner("BondRoster", Vector3.zero, 0f);
            spawner.gameObject.SetActive(true);
            Check.Equal(0, spawner.RefreshNow(), "dash in city_b: his bond lives in caldera -> nobody");
            Check.Equal(0, spawner.SpawnedCount, "SpawnedCount 0");
            Check.Equal("", spawner.CurrentBondId, "CurrentBondId empty");
            Check.Equal(0, ChildCount(spawner), "no children");

            // travel to caldera -> Connie Duchamp (a playable cross-link, still spawned as the decorative bond NPC)
            gm.State.player.currentCityId = Caldera;
            Check.Equal(1, spawner.RefreshNow(), "in caldera -> the bond NPC spawns");
            Check.Equal("connie_duchamp", spawner.CurrentBondId, "dash's bond = connie_duchamp");
            GameObject connie = Child(spawner, "connie_duchamp");
            Check.NotNull(connie, "child Bond_connie_duchamp");
            NpcCharacterPresenter cp = connie.GetComponent<NpcCharacterPresenter>();
            Check.Equal("Char_connie_duchamp", cp.CustomModelKey, "Connie model key");
            Check.InRange(cp.CustomHeight, 1.639f, 1.641f, "Connie manifest height 1.64");
            Check.True(cp.Character.UsesModel, "uses the Char_connie_duchamp model");
            Check.False(cp.Character.IsPlayer, "the cross-link bond is a decorative NPC here, not the player");
            Check.Equal("Connie Duchamp", cp.Character.DisplayName, "bond display name on the nameplate");
            Check.Equal("Bond \u00B7 The cage boss who reads his numbers", connie.GetComponent<WorldTitleTag>().Subtitle, "Connie subtitle");

            // leave the bond city -> despawn
            gm.State.player.currentCityId = CityB;
            Check.Equal(0, spawner.RefreshNow(), "back in city_b -> despawned");
            Check.Equal(0, ChildCount(spawner), "child removed");
            Check.Equal("", spawner.CurrentBondId, "CurrentBondId cleared");

            // cityIdOverride: independent of the player's city (e.g. an editor/scene wired for caldera)
            spawner.Configure(null, Caldera, true, 1.5f);
            Check.Equal(1, spawner.RefreshNow(), "cityIdOverride caldera while the player is in city_b -> 1");
            Check.NotNull(Child(spawner, "connie_duchamp"), "Connie spawned through the override");
            spawner.Configure(null, Ashford, true, 1.5f);
            Check.Equal(0, spawner.RefreshNow(), "cityIdOverride ashford -> dash's bond is not there -> 0");
            spawner.Configure(null, "", true, 1.5f);

            // New York: mo_baptiste -> Mel Osei only in new_york
            gm.NewGame("mo_baptiste");
            Check.Equal(NewYork, gm.State.player.currentCityId, "mo starts in new_york");
            Check.Equal(1, spawner.RefreshNow(), "mo in new_york -> his bond (Mel Osei) spawns");
            Check.Equal("mel_osei", spawner.CurrentBondId, "mo's bond = mel_osei (new_york)");
            Check.Equal(1, spawner.SpawnedCount, "mel spawned");
            Check.NotNull(Child(spawner, "mel_osei"), "child Bond_mel_osei");
            gm.State.player.currentCityId = Ashford;
            Check.Equal(0, spawner.RefreshNow(), "mo in ashford -> no bond NPC");
            gm.State.player.currentCityId = CityB;
            Check.Equal(0, spawner.RefreshNow(), "mo in city_b -> no bond NPC");
            gm.State.player.currentCityId = NewYork;
            Check.Equal(1, spawner.RefreshNow(), "mo back in new_york -> 1");

            // simone <-> desmond: both directions in st_jude, still decorative
            gm.NewGame("simone_beaumont");
            Check.Equal(StJude, gm.State.player.currentCityId, "simone starts in st_jude");
            Check.Equal(1, spawner.RefreshNow(), "simone in st_jude -> desmond spawned");
            Check.Equal("desmond_okane", spawner.CurrentBondId, "simone's bond = desmond_okane");
            Check.Equal("Char_desmond_okane", Child(spawner, "desmond_okane").GetComponent<NpcCharacterPresenter>().CustomModelKey, "desmond model key");
            gm.State.player.currentCityId = Ashford;
            Check.Equal(0, spawner.RefreshNow(), "simone in ashford -> 0");

            gm.NewGame("simone_beaumont"); // state replace resets the city to st_jude
            Check.Equal(1, spawner.RefreshNow(), "NewGame(simone) again -> 1 (back in st_jude)");
            gm.NewGame("desmond_okane");
            Check.Equal(1, spawner.RefreshNow(), "NewGame(desmond_okane) -> 1");
            Check.Equal("simone_beaumont", spawner.CurrentBondId, "desmond's bond = simone_beaumont");
            Check.False(Child(spawner, "simone_beaumont").GetComponent<NpcCharacterPresenter>().Character.IsPlayer, "Simone is a decorative NPC, not the player");

            // legacy run: no characterId -> no bond, no throw
            gm.NewGame();
            Check.Equal("", gm.State.player.characterId, "legacy NewGame(): characterId empty");
            Check.Equal(0, spawner.RefreshNow(), "legacy run -> 0");
            Check.Equal(0, ChildCount(spawner), "no children in a legacy run");
            InstanceProperty.SetValue(null, null);
            GameEvents.Reset();
        }

        // ---------------------------------------------------------------------------------------------
        //  5. events / state replace / throttled Update / disable / destroy / null GameManager
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void Spawner_Events_ThrottledUpdate_DisableDestroy_NullGame()
        {
            Reset();
            RegisterBondModels("Char_gwen_corrigan", "Char_bridie_okane", "Char_griff_doyle", "Char_abel_teller");
            GameManager gm = NewSeededGame("jules_corrigan"); // cedar_crest -> gwen_corrigan
            BondRosterSpawner spawner = NewSpawner("BondRoster", new Vector3(1f, 0f, 1f), 0f);
            spawner.gameObject.SetActive(true);
            Time.deltaTime = 0.5f;
            try
            {
                // OnEnable: subscribes + refreshes (EditMode / harness never call OnEnable by themselves)
                Invoke(OnEnableMethod, spawner);
                Check.Equal(1, spawner.SpawnedCount, "OnEnable with jules_corrigan in cedar_crest -> gwen spawned");
                Check.Equal("gwen_corrigan", spawner.CurrentBondId, "gwen_corrigan");
                Check.NotNull(Child(spawner, "gwen_corrigan"), "child Bond_gwen_corrigan");

                // state replaced (NewGame with another character) -> immediate refresh: swap the bond
                gm.NewGame("mac_tulley");
                Check.Equal(1, spawner.SpawnedCount, "NewGame(mac_tulley) -> OnStateReplaced refreshed");
                Check.Equal("bridie_okane", spawner.CurrentBondId, "now bridie_okane");
                Check.Equal(null, Child(spawner, "gwen_corrigan"), "gwen despawned");
                Check.NotNull(Child(spawner, "bridie_okane"), "bridie spawned");

                // state replaced (legacy NewGame()) -> no character -> despawn
                gm.NewGame();
                Check.Equal(0, spawner.SpawnedCount, "legacy NewGame() -> bond despawned");
                Check.Equal(0, ChildCount(spawner), "no children");

                // state replaced again -> bond back
                gm.NewGame("mac_tulley");
                Check.Equal(1, spawner.SpawnedCount, "NewGame(mac_tulley) again -> 1");

                // throttled periodic refresh (followGameClock): a silent character change is picked up by Update
                gm.State.player.characterId = "joe_teller";   // silent edit: no event (joe's bond abel_teller is also in ashford)
                Invoke(UpdateMethod, spawner);                // timer 0.5 < 1.5
                Invoke(UpdateMethod, spawner);                // timer 1.0 < 1.5
                Check.Equal("bridie_okane", spawner.CurrentBondId, "Update throttled below refreshSeconds (1.5 s)");
                Invoke(UpdateMethod, spawner);                // timer 1.5 -> RefreshNow
                Check.Equal("abel_teller", spawner.CurrentBondId, "Update refreshed at refreshSeconds -> joe's bond abel_teller");

                // followGameClock = false: Update never refreshes; manual RefreshNow still works
                spawner.Configure(null, "", false, 1.5f);
                gm.State.player.characterId = "mac_tulley";   // silent edit
                Invoke(UpdateMethod, spawner);
                Invoke(UpdateMethod, spawner);
                Invoke(UpdateMethod, spawner);
                Invoke(UpdateMethod, spawner);
                Check.Equal("abel_teller", spawner.CurrentBondId, "followGameClock false -> Update does nothing");
                Check.Equal(1, spawner.RefreshNow(), "manual RefreshNow still works");
                Check.Equal("bridie_okane", spawner.CurrentBondId, "manual RefreshNow picked the silent edit up");
                spawner.Configure(null, "", true, 1.5f);

                // OnDisable unsubscribes: state replacement no longer refreshes; manual RefreshNow still works
                Invoke(OnDisableMethod, spawner);
                gm.NewGame("jules_corrigan");
                Check.Equal("bridie_okane", spawner.CurrentBondId, "disabled spawner ignores OnStateReplaced");
                Check.Equal(1, spawner.RefreshNow(), "manual RefreshNow still reconciles while disabled");
                Check.Equal("gwen_corrigan", spawner.CurrentBondId, "gwen after the manual refresh");

                // OnDestroy: unsubscribes + despawns
                Invoke(OnEnableMethod, spawner);
                Check.Equal(1, spawner.SpawnedCount, "re-enabled -> gwen");
                Invoke(OnDestroyMethod, spawner);
                Check.Equal(0, spawner.SpawnedCount, "OnDestroy despawns the bond NPC");
                Check.Equal(0, ChildCount(spawner), "no children after OnDestroy");
                gm.NewGame("mac_tulley");
                Check.Equal(0, spawner.SpawnedCount, "after OnDestroy the state replace is ignored");

                // null GameManager / GameManager without a state / back again
                BondRosterSpawner other = NewSpawner("BondRoster2", Vector3.zero, 0f);
                InstanceProperty.SetValue(null, gm);
                Check.Equal(1, other.RefreshNow(), "sanity: bond spawns with the game attached");
                InstanceProperty.SetValue(null, null);
                Check.Equal(0, other.RefreshNow(), "no GameManager -> 0");
                Check.Equal(0, other.SpawnedCount, "existing child despawned without a game");
                Check.Equal(0, ChildCount(other), "no children without a game");
                GameManager empty = new GameManager(new BalanceConfig(), new WorldCatalog());
                InstanceProperty.SetValue(null, empty);
                Check.Equal(0, other.RefreshNow(), "GameManager without State -> 0");
                InstanceProperty.SetValue(null, gm);
                Check.Equal(1, other.RefreshNow(), "real state again -> 1");
            }
            finally
            {
                Time.deltaTime = 0.016f;
                InstanceProperty.SetValue(null, null);
                GameEvents.Reset();
            }
        }

        // ---------------------------------------------------------------------------------------------
        //  6. unknown model fallback, manifest height, subtitle fitting
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void Spawner_UnknownModel_FallsBack_ManifestHeight_AndSubtitleFit()
        {
            Reset();
            // pure HeightFromManifest on the real manifest
            string text = ManifestText;
            Check.NotNull(text, "character-models.json found");
            Check.InRange(BondRosterSpawner.HeightFromManifest(text, "Char_griff_doyle"), 1.749f, 1.751f, "Char_griff_doyle height 1.75");
            Check.InRange(BondRosterSpawner.HeightFromManifest(text, "Char_mel_osei"), 1.729f, 1.731f, "Char_mel_osei height 1.73");
            Check.InRange(BondRosterSpawner.HeightFromManifest(text, "Char_trix_salazar"), 1.699f, 1.701f, "Char_trix_salazar height 1.70");
            Check.InRange(BondRosterSpawner.HeightFromManifest(text, "Char_mac_tulley"), 1.779f, 1.781f, "Char_mac_tulley height 1.78");
            Check.InRange(BondRosterSpawner.HeightFromManifest(text, "Darlene"), 1.679f, 1.681f, "base model Darlene height 1.68");
            Check.Equal(0f, BondRosterSpawner.HeightFromManifest(text, "Char_nobody"), "unknown key -> 0");
            Check.Equal(0f, BondRosterSpawner.HeightFromManifest(text, ""), "empty key -> 0");
            Check.Equal(0f, BondRosterSpawner.HeightFromManifest(null, "Char_griff_doyle"), "null manifest -> 0");
            Check.Equal(0f, BondRosterSpawner.HeightFromManifest("not json at all", "Char_griff_doyle"), "garbage manifest -> 0");
            Check.Equal(0f, BondRosterSpawner.HeightFromManifest("{\"x\": {\"key\": \"Char_x\"}}", "Char_x"), "entry without height -> 0");
            foreach (string key in Models.CharKeys) Check.True(BondRosterSpawner.HeightFromManifest(text, key) > 1.4f, key + ": manifest height parses (> 1.4 m)");

            // subtitle fitting (WorldLabelFit, 44-char cap)
            Check.Equal("Bond", BondRosterSpawner.SubtitleFor(null), "null glance -> 'Bond'");
            Check.Equal("Bond", BondRosterSpawner.SubtitleFor("   "), "blank glance -> 'Bond'");
            Check.Equal("Bond \u00B7 The feed-store owner", BondRosterSpawner.SubtitleFor("The feed-store owner"), "short glance passes through");
            string longGlance = "Her old partner-in-shifts; keeps her daughter"; // 45 chars -> 52 with the prefix
            string fitted = BondRosterSpawner.SubtitleFor(longGlance);
            Check.True(fitted.Length <= WorldLabelFit.SubtitleMaxChars, "long glance fitted to the 44-char subtitle cap (" + fitted.Length + ": " + fitted + ")");
            Check.True(fitted.StartsWith("Bond \u00B7 Her old partner-in-shifts", StringComparison.Ordinal), "fit keeps whole words: " + fitted);
            Check.True(fitted.EndsWith(WorldLabelFit.Ellipsis, StringComparison.Ordinal), "cut text ends with the ellipsis: " + fitted);
            Check.Equal(WorldLabelFit.Subtitle("Bond \u00B7 " + longGlance), fitted, "SubtitleFor == WorldLabelFit.Subtitle('Bond · ' + glance)");

            // unknown model key on the bond: still spawns the decorative NPC on the procedural Customer fallback
            Reset();
            WorldCatalog cat = Seeded;
            PlayableCharacterData mac = cat.FindPlayableCharacter("mac_tulley");
            string savedKey = mac.bondModelKey;
            string savedGlance = mac.bondGlance;
            mac.bondModelKey = "Char_nobody";
            mac.bondGlance = longGlance;
            GameManager gm = NewSeededGame("mac_tulley");
            BondRosterSpawner spawner = NewSpawner("BondRoster", Vector3.zero, 0f);
            spawner.gameObject.SetActive(true);
            Check.Equal(1, spawner.RefreshNow(), "unknown model key: the bond NPC still spawns (fallback)");
            GameObject child = Child(spawner, "bridie_okane");
            Check.NotNull(child, "child Bond_bridie_okane");
            NpcCharacterPresenter presenter = child.GetComponent<NpcCharacterPresenter>();
            Check.Equal("Char_nobody", presenter.CustomModelKey, "presenter keeps the requested key");
            Check.Equal(0f, presenter.CustomHeight, "no manifest height for an unknown model -> 0 (default sizing)");
            ProceduralCharacter pc = presenter.Character;
            Check.NotNull(pc, "fallback character built");
            Check.False(pc.UsesModel, "Char_nobody is not imported -> procedural Customer fallback");
            Check.Equal("Char_nobody", pc.ModelKey, "character reports the requested key");
            Check.Equal("Bridie O'Kane", pc.DisplayName, "fallback keeps the bond name");
            Check.Equal(2, pc.Renderers.Length, "fallback = procedural body + head (2 renderers)");
            Check.InRange(pc.Height, CharacterPresets.CustomerDefaultHeight - 0.001f, CharacterPresets.CustomerDefaultHeight + 0.001f, "fallback height = Customer default 1.76");
            Check.Equal("Bridie O'Kane", pc.gameObject.GetComponentsInChildren<CharacterNameplate>(true)[0].DisplayText, "fallback nameplate");
            WorldTitleTag tag = child.GetComponent<WorldTitleTag>();
            Check.Equal("Bridie O'Kane", tag.Title, "tag title");
            Check.Equal(fitted, tag.Subtitle, "long glance fitted in the tag subtitle");
            Check.True(tag.Subtitle.Length <= 44, "tag subtitle within the 44-char cap");
            mac.bondModelKey = savedKey;
            mac.bondGlance = savedGlance;

            // no manifest TextAsset in Resources (model imported, height unknown) -> height 0, default 1.76 m
            Reset(false);
            RegisterBondModels("Char_griff_doyle");
            GameManager gm2 = NewSeededGame("bridie_okane");
            BondRosterSpawner s2 = NewSpawner("BondRoster", Vector3.zero, 0f);
            s2.gameObject.SetActive(true);
            Check.Equal(1, s2.RefreshNow(), "without the manifest TextAsset the bond still spawns");
            NpcCharacterPresenter p2 = Child(s2, "griff_doyle").GetComponent<NpcCharacterPresenter>();
            Check.Equal(0f, p2.CustomHeight, "no manifest -> CustomHeight 0");
            Check.True(p2.Character.UsesModel, "uses the model");
            Check.InRange(p2.Character.Height, CharacterPresets.CustomerDefaultHeight - 0.001f, CharacterPresets.CustomerDefaultHeight + 0.001f, "height default 1.76 m when the manifest is missing");
            InstanceProperty.SetValue(null, null);
            GameEvents.Reset();
        }
    }
}
