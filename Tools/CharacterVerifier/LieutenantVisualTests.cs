// Leap 2 (L6 "The Machine"): 26 lieutenant presentation looks — Resources/Characters/lieutenants.json +
// LieutenantVisualLibrary (loaded with Resources.Load<TextAsset> + JsonUtility; the harness stubs
// JsonUtility.FromJson with MiniJson, so the REAL library code parses the REAL JSON file here).
// Every look is applied to NpcCharacterPresenter custom-recipe mode and built through the real
// CharacterAssembler / ProceduralCharacter path with fake limbed CustomerA/CustomerB models.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Underlord.Gameplay;
using Underlord.Gameplay.Characters;
using Underlord.Gameplay.Characters.Nameplates;

namespace Underlord.CharacterVerifier
{
    public class LieutenantVisualTests
    {
        private const string ResourcePath = "Characters/lieutenants";
        private const string RelativeJsonPath = "Assets/_Project/Resources/Characters/lieutenants.json";

        private static readonly string[] Archetypes = { "bookkeeper", "enforcer", "connector", "chemist", "driver", "muscle" };
        private static readonly int[] ForbiddenSeeds = { 0, 5, 12, 14, 25, 41 }; // presets (0) + Leap 1 recruit picks

        // archetype -> allowed height band (design ranges in docs/art/characters/lieutenants.md)
        private static readonly float[] BandMin = { 1.60f, 1.80f, 1.70f, 1.64f, 1.70f, 1.84f };
        private static readonly float[] BandMax = { 1.74f, 1.92f, 1.82f, 1.76f, 1.84f, 1.94f };

        private static string _jsonText;
        private static bool _jsonProbed;
        private static string _jsonStatus;

        private static string JsonText { get { ProbeJson(); return _jsonText; } }
        private static bool JsonFound { get { ProbeJson(); return _jsonText != null; } }

        private static void ProbeJson()
        {
            if (_jsonProbed) return;
            _jsonProbed = true;
            string found = FindJsonFile();
            if (found == null)
            {
                _jsonStatus = "  [lieutenants] " + RelativeJsonPath + " not found (searched up from cwd and app base) - JSON tests skipped";
                Console.WriteLine(_jsonStatus);
                return;
            }
            _jsonText = File.ReadAllText(found);
            _jsonStatus = "  [lieutenants] loaded " + RelativeJsonPath + " (" + _jsonText.Length + " bytes)";
            Console.WriteLine(_jsonStatus);
        }

        private static string FindJsonFile()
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
                    string direct = Path.Combine(dir.FullName, RelativeJsonPath.Replace('/', Path.DirectorySeparatorChar));
                    if (File.Exists(direct)) return direct;
                    string underGame = Path.Combine(dir.FullName, "game", RelativeJsonPath.Replace('/', Path.DirectorySeparatorChar));
                    if (File.Exists(underGame)) return underGame;
                    dir = dir.Parent;
                }
            }
            return null;
        }

        // ---------------------------------------------------------------------------------------------
        //  helpers
        // ---------------------------------------------------------------------------------------------

        private static void Reset(bool registerJson)
        {
            Resources.Clear();
            LieutenantVisualLibrary.ResetCache();
            CharacterModelLibrary.ResetCache();
            CharacterMaterials.ClearCache();
            NameplateAttacher.Calls.Clear();
            Debug.Logs.Clear();
            Debug.Warnings.Clear();
            if (registerJson && JsonFound) Resources.Register(ResourcePath, new TextAsset(JsonText));
        }

        private static int CountWarnings(string contains)
        {
            int n = 0;
            for (int i = 0; i < Debug.Warnings.Count; i++)
            {
                if (Debug.Warnings[i] != null && Debug.Warnings[i].IndexOf(contains, StringComparison.Ordinal) >= 0) n++;
            }
            return n;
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
            limb.AddComponent<MeshRenderer>().sharedMaterials = Mats(materialName);
            return limb;
        }

        /// <summary>Fake imported limbed customer FBX: root "&lt;key&gt;" body, Head, LegL/LegR/ArmL/ArmR (6 renderers).</summary>
        private static GameObject MakeLimbedModel(string key)
        {
            string prefix = "M_" + key + "_";
            GameObject root = new GameObject(key);
            root.AddComponent<MeshRenderer>().sharedMaterials = Mats(prefix + "skin", prefix + "top", prefix + "topAccent", prefix + "eye");
            GameObject head = new GameObject("Head");
            head.transform.SetParent(root.transform, false);
            head.transform.localPosition = new Vector3(0f, 1.50f, 0f);
            head.AddComponent<MeshRenderer>().sharedMaterials = Mats(prefix + "skin", prefix + "hair", prefix + "mouth");
            AddLimb(root, "LegL", new Vector3(-0.088f, 0.955f, 0.006f), prefix + "bottom");
            AddLimb(root, "LegR", new Vector3(0.088f, 0.955f, 0.006f), prefix + "bottom");
            AddLimb(root, "ArmL", new Vector3(-0.154f, 1.422f, 0f), prefix + "top");
            AddLimb(root, "ArmR", new Vector3(0.154f, 1.422f, 0f), prefix + "top");
            return root;
        }

        private static NpcCharacterPresenter NewInactivePresenter(string name)
        {
            GameObject root = new GameObject(name);
            root.SetActive(false);
            return root.AddComponent<NpcCharacterPresenter>();
        }

        private static string LookSignature(ProceduralCharacter pc)
        {
            CharacterRecipe r = pc.Recipe;
            return pc.ModelKey + "|" + r.Palette.skin + "|" + r.Palette.top + "|" + r.Palette.bottom + "|" + r.Build + "|" + r.Hat + "|"
                + r.Hair + "|" + r.Top + "|" + r.Shoes + "|" + r.Accessory + "|" + r.FacialHair;
        }

        // ---------------------------------------------------------------------------------------------
        //  1. the JSON file itself (contract check with the harness' own MiniJson reader)
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void LieutenantJson_Contract_26Entries_RoundRobinIdsSeedsHeights()
        {
            if (!JsonFound)
            {
                Console.WriteLine("  [lieutenants] JSON missing - LieutenantJson_Contract skipped");
                return;
            }
            JsonObject root = MiniJson.Parse(JsonText) as JsonObject;
            Check.NotNull(root, "lieutenants.json root is an object");
            Check.True(root.Has("count"), "has count");
            Check.Equal(26, (int)(double)root["count"], "count == 26");
            List<object> list = root["lieutenants"] as List<object>;
            Check.NotNull(list, "lieutenants array");
            Check.Equal(26, list.Count, "26 lieutenant entries");

            HashSet<int> seeds = new HashSet<int>();
            HashSet<string> ids = new HashSet<string>();
            int evenCount = 0, oddCount = 0;
            float[] archMin = { 99f, 99f, 99f, 99f, 99f, 99f };
            float[] archMax = { -99f, -99f, -99f, -99f, -99f, -99f };
            List<float>[] archHeights = new List<float>[6];
            for (int a = 0; a < 6; a++) archHeights[a] = new List<float>();

            for (int i = 0; i < 26; i++)
            {
                JsonObject e = list[i] as JsonObject;
                Check.NotNull(e, "entry " + i + " is an object");
                string id = e["id"] as string;
                string arch = e["archetype"] as string;
                int seed = (int)(double)e["seed"];
                float height = (float)(double)e["height"];
                Check.Equal(0d, (double)e["yawOffset"], "entry " + i + " yawOffset 0");

                string expectedId = "lt_" + (i + 1).ToString("00", System.Globalization.CultureInfo.InvariantCulture);
                Check.Equal(expectedId, id, "id at position " + i);
                Check.True(ids.Add(id), "id " + id + " unique");
                Check.Equal(Archetypes[i % 6], arch, "archetype at " + id + " = Archetypes[(index) % 6] (Core round-robin order)");

                Check.True(seeds.Add(seed), "seed " + seed + " unique (" + id + ")");
                Check.False(Array.IndexOf(ForbiddenSeeds, seed) >= 0, "seed " + seed + " (" + id + ") avoids preset 0 and the recruit seeds 5/12/14/25/41");
                if ((seed & 1) == 0) evenCount++; else oddCount++;

                Check.InRange(height, 1.58f, 1.94f, "height of " + id + " inside 1.58-1.94");
                Check.InRange(height, CharacterModelLibrary.DefaultHeight("CustomerA") * 0.5f, 1.95f, "height within the presenter clamp range (sanity)");
                int slot = i % 6;
                Check.InRange(height, BandMin[slot], BandMax[slot], "height of " + id + " (" + arch + ") inside its archetype band");
                if (height < archMin[slot]) archMin[slot] = height;
                if (height > archMax[slot]) archMax[slot] = height;
                if (!archHeights[slot].Contains(height)) archHeights[slot].Add(height);
            }
            Check.Equal(13, evenCount, "13 even seeds (CustomerA model)");
            Check.Equal(13, oddCount, "13 odd seeds (CustomerB model)");
            for (int a = 0; a < 6; a++)
            {
                Check.True(archHeights[a].Count >= 2, "archetype " + Archetypes[a] + " has varied heights (" + archHeights[a].Count + " distinct)");
                Check.True(archMax[a] - archMin[a] >= 0.05f, "archetype " + Archetypes[a] + " height spread >= 0.05 m (" + archMin[a] + ".." + archMax[a] + ")");
            }
            // tallest archetypes read as muscle/enforcer, smallest as bookkeeper/chemist
            float[] mean = new float[6];
            for (int i = 0; i < 26; i++)
            {
                JsonObject e = list[i] as JsonObject;
                mean[i % 6] += (float)(double)e["height"];
            }
            for (int a = 0; a < 6; a++) mean[a] /= (a == 4 || a == 5 ? 4f : 5f); // connector/chemist/driver/muscle have 4 entries
            Check.True(mean[5] > mean[0], "muscle taller on average than bookkeeper");
            Check.True(mean[1] > mean[2], "enforcer taller on average than connector");
            Check.True(mean[3] < mean[4], "chemist shorter on average than driver");
            Console.WriteLine("  lieutenants: 26 entries, seeds 26 distinct, parity A/B " + evenCount + "/" + oddCount
                + ", heights " + "bookkeeper " + archMin[0].ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "-" + archMax[0].ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                + " enforcer " + archMin[1].ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "-" + archMax[1].ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                + " connector " + archMin[2].ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "-" + archMax[2].ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                + " chemist " + archMin[3].ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "-" + archMax[3].ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                + " driver " + archMin[4].ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "-" + archMax[4].ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                + " muscle " + archMin[5].ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "-" + archMax[5].ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
        }

        // ---------------------------------------------------------------------------------------------
        //  2. library loading through Resources + JsonUtility (stubbed) on the real JSON
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void LieutenantLibrary_LoadsJson_ExposesAll26Looks()
        {
            if (!JsonFound) return;
            Reset(true);
            Check.Equal(26, LieutenantVisualLibrary.Count, "Count 26");
            Check.True(LieutenantVisualLibrary.LoadedFromJson, "loaded from the JSON asset");
            Check.Equal(0, CountWarnings("LieutenantVisualLibrary"), "no load warning when the JSON is present");
            Check.Equal(26, LieutenantVisualLibrary.ExpectedCount, "ExpectedCount 26");
            Check.Equal(6, LieutenantVisualLibrary.ArchetypeCount, "ArchetypeCount 6");
            Check.Equal(6, LieutenantVisualLibrary.Archetypes.Length, "6 archetype labels");
            for (int a = 0; a < 6; a++) Check.Equal(Archetypes[a], LieutenantVisualLibrary.Archetypes[a], "Archetypes[" + a + "]");
            Check.Equal("Characters/lieutenants", LieutenantVisualLibrary.ResourcePath, "ResourcePath");

            JsonObject root = MiniJson.Parse(JsonText) as JsonObject;
            List<object> list = root["lieutenants"] as List<object>;
            HashSet<int> seeds = new HashSet<int>();
            for (int i = 0; i < 26; i++)
            {
                JsonObject e = list[i] as JsonObject;
                LieutenantLook look;
                Check.True(LieutenantVisualLibrary.TryGet(i, out look), "TryGet(" + i + ")");
                Check.Equal(i, look.Index, "look.Index");
                Check.Equal((string)e["id"], look.Id, "look.Id at " + i);
                Check.Equal((string)e["archetype"], look.Archetype, "look.Archetype at " + i);
                Check.Equal((int)(double)e["seed"], look.Seed, "look.Seed at " + i);
                Check.Equal((float)(double)e["height"], look.Height, "look.Height at " + i);
                Check.Equal((float)(double)e["yawOffset"], look.YawOffset, "look.YawOffset at " + i);
                Check.Equal(Archetypes[i % 6], look.Archetype, "archetype round-robin at index " + i);
                Check.Equal("lt_" + (i + 1).ToString("00", System.Globalization.CultureInfo.InvariantCulture), look.Id, "id at index " + i);
                string expectedModel = (look.Seed & 1) == 0 ? "CustomerA" : "CustomerB";
                Check.Equal(expectedModel, look.ModelKey, "ModelKey from seed parity for " + look.Id);
                Check.True(seeds.Add(look.Seed), "seed distinct in library view");
                Check.InRange(look.Height, 1.58f, 1.94f, "load height range for " + look.Id);

                Check.Equal(look.Id, LieutenantVisualLibrary.IdFor(i), "IdFor(" + i + ")");
                Check.Equal(i, LieutenantVisualLibrary.IndexOfId(look.Id), "IndexOfId(" + look.Id + ")");
                Check.Equal(look.Archetype, LieutenantVisualLibrary.ArchetypeFor(i), "ArchetypeFor(" + i + ")");
                Check.Equal(look.Seed, LieutenantVisualLibrary.SeedFor(i), "SeedFor(" + i + ")");
                Check.Equal(look.Height, LieutenantVisualLibrary.HeightFor(i), "HeightFor(" + i + ")");
                Check.Equal(look.YawOffset, LieutenantVisualLibrary.YawOffsetFor(i), "YawOffsetFor(" + i + ")");

                LieutenantLook byId;
                Check.True(LieutenantVisualLibrary.TryGetById(look.Id, out byId), "TryGetById(" + look.Id + ")");
                Check.Equal(look.Id, byId.Id, "byId.Id");
                Check.Equal(look.Seed, byId.Seed, "byId.Seed");
                Check.Equal(look.Height, byId.Height, "byId.Height");
                Check.Equal(i, byId.Index, "byId.Index");

                // palette label matches the seeded customer palette set
                CharacterRecipe recipe = CharacterRecipeGenerator.Customer(look.Seed);
                int paletteIndex = -1;
                for (int p = 0; p < CharacterPresets.CustomerPalettes.Length; p++)
                {
                    CharacterPalette pal = CharacterPresets.CustomerPalettes[p];
                    if (pal.skin == recipe.Palette.skin && pal.top == recipe.Palette.top && pal.bottom == recipe.Palette.bottom && pal.hair == recipe.Palette.hair) paletteIndex = p;
                }
                Check.True(paletteIndex >= 0, "seed " + look.Seed + " maps to a customer palette set");
                Check.Equal(CharacterPresets.CustomerPaletteLabels[paletteIndex], look.PaletteLabel, "look.PaletteLabel for " + look.Id);
            }

            LieutenantLook none;
            Check.False(LieutenantVisualLibrary.TryGet(-1, out none), "TryGet(-1) false");
            Check.False(LieutenantVisualLibrary.TryGet(26, out none), "TryGet(26) false");
            Check.False(LieutenantVisualLibrary.TryGet(999, out none), "TryGet(999) false");
            Check.False(LieutenantVisualLibrary.TryGetById("lt_00", out none), "TryGetById(lt_00) false");
            Check.False(LieutenantVisualLibrary.TryGetById("lt_27", out none), "TryGetById(lt_27) false");
            Check.False(LieutenantVisualLibrary.TryGetById(null, out none), "TryGetById(null) false");
            Check.False(LieutenantVisualLibrary.TryGetById("", out none), "TryGetById('') false");
            Check.Equal(-1, LieutenantVisualLibrary.IndexOfId("lt_99"), "IndexOfId unknown -1");
            Check.Equal(-1, LieutenantVisualLibrary.IndexOfId(null), "IndexOfId null -1");
            Check.Equal("lt_27", LieutenantVisualLibrary.IdFor(26), "IdFor is a pure formatter");
            Check.Equal(Archetypes[2], LieutenantVisualLibrary.ArchetypeFor(32), "ArchetypeFor out of range keeps the round-robin (32 % 6 = 2)");
        }

        [Test]
        private void LieutenantLibrary_MissingOrBrokenJson_UsesDeterministicFallback_NoThrow()
        {
            // (a) no JSON asset at all
            Reset(false);
            Check.Equal(26, LieutenantVisualLibrary.Count, "fallback Count 26");
            Check.False(LieutenantVisualLibrary.LoadedFromJson, "fallback in use");
            Check.Equal(1, CountWarnings("LieutenantVisualLibrary"), "one load warning");
            Check.True(CountWarnings("lieutenants.json") >= 1 || CountWarnings("Characters/lieutenants") >= 1, "warning names the missing asset");
            Check.Equal(26, LieutenantVisualLibrary.Count, "Count again does not warn twice");
            Check.Equal(1, CountWarnings("LieutenantVisualLibrary"), "still one warning");

            HashSet<int> seeds = new HashSet<int>();
            HashSet<string> ids = new HashSet<string>();
            int even = 0, odd = 0;
            for (int i = 0; i < 26; i++)
            {
                LieutenantLook look;
                Check.True(LieutenantVisualLibrary.TryGet(i, out look), "fallback TryGet(" + i + ")");
                Check.Equal(i, look.Index, "fallback Index");
                Check.Equal("lt_" + (i + 1).ToString("00", System.Globalization.CultureInfo.InvariantCulture), look.Id, "fallback Id");
                Check.Equal(Archetypes[i % 6], look.Archetype, "fallback archetype round-robin");
                Check.True(seeds.Add(look.Seed), "fallback seeds distinct (" + look.Id + ")");
                Check.True(ids.Add(look.Id), "fallback ids distinct");
                Check.False(Array.IndexOf(ForbiddenSeeds, look.Seed) >= 0, "fallback seed avoids preset/recruit seeds");
                Check.InRange(look.Height, 1.50f, 1.95f, "fallback height inside the presenter clamp range");
                Check.Equal(0f, look.YawOffset, "fallback yawOffset 0");
                if ((look.Seed & 1) == 0) even++; else odd++;
            }
            Check.Equal(13, even, "fallback parity 13 even");
            Check.Equal(13, odd, "fallback parity 13 odd");
            Check.Equal(163, LieutenantVisualLibrary.SeedFor(0), "fallback seed 0 = 163 (deterministic)");
            Check.Equal(163 + 7 * 12, LieutenantVisualLibrary.SeedFor(12), "fallback seed 12 = 163 + 7*12");
            Check.Equal(1.62f + 0.05f * 4, LieutenantVisualLibrary.HeightFor(10), "fallback height 10 = 1.62 + 0.05*(10 % 6)");

            // the fallback still drives a presenter
            NpcCharacterPresenter p = NewInactivePresenter("FallbackLt");
            Check.True(LieutenantVisualLibrary.Apply(p, 7, "Fallback Seven"), "Apply works on the fallback table");
            Check.Equal(163 + 7 * 7, p.CustomSeed, "fallback seed applied");
            Check.Equal("Fallback Seven", p.CustomDisplayName, "fallback display name applied");

            // (b) broken JSON text -> fallback, warning, no exception
            Reset(false);
            Resources.Register(ResourcePath, new TextAsset("{ this is not json"));
            Check.Equal(26, LieutenantVisualLibrary.Count, "broken JSON -> fallback Count 26");
            Check.False(LieutenantVisualLibrary.LoadedFromJson, "broken JSON not marked loaded");
            Check.Equal(1, CountWarnings("could not parse") + CountWarnings("no lieutenants"), "broken JSON warns once");
            Check.Equal(163, LieutenantVisualLibrary.SeedFor(0), "broken JSON -> fallback seeds");

            // (c) valid JSON with an empty list -> fallback
            Reset(false);
            Resources.Register(ResourcePath, new TextAsset("{ \"count\": 0, \"lieutenants\": [] }"));
            Check.Equal(26, LieutenantVisualLibrary.Count, "empty lieutenants -> fallback Count 26");
            Check.False(LieutenantVisualLibrary.LoadedFromJson, "empty lieutenants not marked loaded");
            Check.Equal(1, CountWarnings("LieutenantVisualLibrary"), "empty lieutenants warns once");

            // (d) a JSON with a shorter list loads that list as-is (missing IDs still resolved by id for the loaded ones only)
            Reset(false);
            Resources.Register(ResourcePath, new TextAsset("{ \"count\": 2, \"lieutenants\": [ { \"id\": \"lt_01\", \"archetype\": \"bookkeeper\", \"seed\": 201, \"height\": 3.5, \"yawOffset\": 12 }, { \"id\": \"lt_02\", \"archetype\": \"enforcer\", \"seed\": 202, \"height\": 0, \"yawOffset\": 0 } ] }"));
            Check.Equal(2, LieutenantVisualLibrary.Count, "short JSON -> 2 looks");
            Check.True(LieutenantVisualLibrary.LoadedFromJson, "short JSON loaded");
            LieutenantLook l0, l1;
            Check.True(LieutenantVisualLibrary.TryGet(0, out l0), "short TryGet(0)");
            Check.Equal(201, l0.Seed, "short seed");
            Check.InRange(l0.Height, 1.95f, 1.95f, "height above 1.95 is clamped on load");
            Check.Equal(12f, l0.YawOffset, "yawOffset loaded");
            Check.True(LieutenantVisualLibrary.TryGet(1, out l1), "short TryGet(1)");
            Check.InRange(l1.Height, 1.70f, 1.70f, "0 height falls back to 1.70 on load");
            Check.False(LieutenantVisualLibrary.TryGet(2, out l1), "short TryGet(2) false");

            // (e) and the real table loads again after a reset (when the JSON file is present in this run)
            if (JsonFound)
            {
                Reset(true);
                Check.True(LieutenantVisualLibrary.LoadedFromJson, "real JSON loads after fallback");
                Check.Equal(26, LieutenantVisualLibrary.Count, "Count 26 from JSON");
            }
        }

        // ---------------------------------------------------------------------------------------------
        //  3. Apply — pure field mapping
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void LieutenantLibrary_Apply_SetsPresenterCustomFields_ForAll26()
        {
            if (!JsonFound) return;
            Reset(true);
            for (int i = 0; i < 26; i++)
            {
                LieutenantLook look;
                Check.True(LieutenantVisualLibrary.TryGet(i, out look), "TryGet " + i);
                NpcCharacterPresenter presenter = NewInactivePresenter("Lt_" + look.Id);
                string displayName = "Lieutenant " + look.Id;
                Check.True(LieutenantVisualLibrary.Apply(presenter, i, displayName), "Apply(" + i + ") returns true");
                Check.True(presenter.UseCustomRecipe, look.Id + ": custom-recipe mode on");
                Check.Equal(CharacterArchetype.Customer, presenter.CustomArchetype, look.Id + ": civilian Customer archetype");
                Check.Equal(look.Seed, presenter.CustomSeed, look.Id + ": customSeed");
                Check.Equal(displayName, presenter.CustomDisplayName, look.Id + ": customDisplayName");
                Check.Equal(look.Height, presenter.CustomHeight, look.Id + ": customHeight");
                Check.Equal(look.YawOffset, presenter.YawOffsetDegrees, look.Id + ": yawOffset");
                Check.Equal(null, presenter.Character, look.Id + ": Apply only configures — nothing built until activation");

                CharacterRecipe recipe = presenter.BuildRecipe();
                Check.Equal(displayName, recipe.DisplayName, look.Id + ": recipe display name");
                Check.Equal(CharacterArchetype.Customer, recipe.Archetype, look.Id + ": recipe archetype");
                Check.Equal(look.Seed, recipe.Seed, look.Id + ": recipe seed");
                Check.InRange(recipe.Height, look.Height - 1e-3f, look.Height + 1e-3f, look.Id + ": recipe height");
                Check.Equal(0, recipe.Validate().Count, look.Id + ": recipe validates");
                Check.Equal(look.ModelKey, CharacterModelLibrary.ModelKeyFor(recipe), look.Id + ": model key = seed parity");
            }
        }

        [Test]
        private void LieutenantLibrary_ApplyById_And_OutOfRangeWarns()
        {
            if (!JsonFound) return;
            Reset(true);

            NpcCharacterPresenter p = NewInactivePresenter("ByldLt");
            Check.True(LieutenantVisualLibrary.ApplyById(p, "lt_12", "Vex"), "ApplyById(lt_12) true");
            LieutenantLook look;
            Check.True(LieutenantVisualLibrary.TryGet(11, out look), "TryGet(11)");
            Check.Equal(look.Seed, p.CustomSeed, "ApplyById applied index 11's seed");
            Check.Equal(look.Height, p.CustomHeight, "ApplyById applied index 11's height");
            Check.Equal("Vex", p.CustomDisplayName, "ApplyById display name");
            Check.True(p.UseCustomRecipe, "ApplyById switches to custom mode");

            // failures: false + one warning each, presenter untouched
            Reset(true);
            NpcCharacterPresenter fresh = NewInactivePresenter("FreshLt");
            Check.False(LieutenantVisualLibrary.Apply(null, 0, "x"), "Apply(null) false");
            Check.Equal(1, Debug.Warnings.Count, "Apply(null) warns once");
            Check.False(LieutenantVisualLibrary.Apply(fresh, -1, "x"), "Apply(-1) false");
            Check.False(LieutenantVisualLibrary.Apply(fresh, 26, "x"), "Apply(26) false");
            Check.False(LieutenantVisualLibrary.Apply(fresh, 999, "x"), "Apply(999) false");
            Check.Equal(4, Debug.Warnings.Count, "each bad index warns");
            Check.True(Debug.Warnings[1].IndexOf("index -1") >= 0, "warning names the bad index (-1)");
            Check.True(Debug.Warnings[2].IndexOf("index 26") >= 0, "warning names the bad index (26)");
            Check.False(fresh.UseCustomRecipe, "failed Apply leaves the presenter in preset mode");
            Check.Equal(0, fresh.CustomSeed, "failed Apply leaves customSeed untouched");
            Check.Equal(null, fresh.Character, "failed Apply builds nothing");

            Check.False(LieutenantVisualLibrary.ApplyById(null, "lt_01", "x"), "ApplyById(null presenter) false");
            Check.False(LieutenantVisualLibrary.ApplyById(fresh, "lt_99", "x"), "ApplyById unknown id false");
            Check.False(LieutenantVisualLibrary.ApplyById(fresh, null, "x"), "ApplyById(null id) false");
            Check.Equal(7, Debug.Warnings.Count, "each failed ApplyById warns once");
            Check.False(fresh.UseCustomRecipe, "still preset mode after failed ApplyById calls");

            // blank display name keeps the generated customer name
            NpcCharacterPresenter blank = NewInactivePresenter("BlankLt");
            Check.True(LieutenantVisualLibrary.Apply(blank, 4, null), "Apply with null name true");
            Check.Equal(string.Empty, blank.CustomDisplayName, "null name stored as empty");
            Check.Equal(CharacterRecipeGenerator.Customer(LieutenantVisualLibrary.SeedFor(4)).DisplayName, blank.BuildRecipe().DisplayName, "blank name keeps the generated customer name");
        }

        // ---------------------------------------------------------------------------------------------
        //  4. the 26 recipes through the real presenter -> spawn code path
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void LieutenantLibrary_26Characters_BuildValidDistinctDeterministicModels()
        {
            if (!JsonFound) return;
            Reset(true);
            Resources.Register("Characters/CustomerA", MakeLimbedModel("CustomerA"));
            Resources.Register("Characters/CustomerB", MakeLimbedModel("CustomerB"));
            CharacterModelLibrary.ResetCache();

            HashSet<string> signatures = new HashSet<string>();
            HashSet<int> seeds = new HashSet<int>();
            HashSet<string> heights = new HashSet<string>();
            int even = 0, odd = 0;
            string[] prevAdjacent = new string[26];
            string[] palettePerIndex = new string[26];
            int[] paletteIndexPerIndex = new int[26];

            for (int i = 0; i < 26; i++)
            {
                LieutenantLook look;
                Check.True(LieutenantVisualLibrary.TryGet(i, out look), "TryGet " + i);
                string displayName = "Lieutenant " + (i + 1).ToString("00", System.Globalization.CultureInfo.InvariantCulture);

                GameObject root = new GameObject("LtRoot_" + look.Id);
                root.transform.position = new Vector3(i * 2f, 0f, 0f);
                root.SetActive(false);
                NpcCharacterPresenter presenter = root.AddComponent<NpcCharacterPresenter>();
                Check.True(LieutenantVisualLibrary.Apply(presenter, i, displayName), "Apply(" + i + ")");
                // EditMode does not run Awake on activation, so build through the presenter's public hook (the
                // same method Awake calls in play mode); the stub's SetActive(true) afterwards also exercises
                // Awake -> EnsureCharacter idempotency (same character, no second build / nameplate).
                ProceduralCharacter pc = presenter.EnsureCharacter();
                Check.NotNull(pc, look.Id + ": character built via presenter.EnsureCharacter()");
                Check.True(ReferenceEquals(pc, presenter.Character), look.Id + ": presenter.Character exposes the built character");
                root.SetActive(true);
                Check.True(ReferenceEquals(pc, presenter.Character), look.Id + ": raising Awake after EnsureCharacter reuses the same character");
                Check.Equal(displayName, pc.DisplayName, look.Id + ": DisplayName");
                Check.Equal("Character_Customer_" + displayName, pc.gameObject.name, look.Id + ": body root name");
                Check.True(pc.UsesModel, look.Id + ": model path");
                Check.Equal(look.ModelKey, pc.ModelKey, look.Id + ": model key = seed parity");
                if ((look.Seed & 1) == 0) even++; else odd++;
                Check.Equal(6, pc.Renderers.Length, look.Id + ": 6 renderers (body + head + 4 limbs)");
                CharacterWalkAnimator walk = pc.gameObject.GetComponent<CharacterWalkAnimator>();
                Check.NotNull(walk, look.Id + ": walk animator on the limbed customer model");
                Check.Equal(4, walk.LimbCount, look.Id + ": 4 limbs");
                Check.Equal("LegL,LegR,ArmL,ArmR", walk.LimbNames, look.Id + ": LimbNames");
                Check.InRange(pc.Height, look.Height - 1e-3f, look.Height + 1e-3f, look.Id + ": height " + look.Height);
                Check.InRange(pc.gameObject.GetComponent<CapsuleCollider>().height, look.Height - 1e-3f, look.Height + 1e-3f, look.Id + ": collider height");
                Check.InRange(pc.HeadAnchor.localPosition.y, look.Height + 0.17f - 1e-3f, look.Height + 0.17f + 1e-3f, look.Id + ": HeadAnchor");
                Transform model = pc.gameObject.transform.Find("Model");
                float expectedScale = pc.Recipe.Height / CharacterModelLibrary.DefaultHeight(look.ModelKey);
                Check.InRange(model.localScale.x, expectedScale - 1e-3f, expectedScale + 1e-3f, look.Id + ": model scale follows the lieutenant height");

                CharacterNameplate[] plates = pc.gameObject.GetComponentsInChildren<CharacterNameplate>(true);
                Check.Equal(1, plates.Length, look.Id + ": one nameplate");
                Check.Equal(displayName, plates[0].DisplayText, look.Id + ": nameplate text = Core name passed to Apply");
                Check.Equal(pc.gameObject.name + "|" + displayName + "|HeadAnchor", NameplateAttacher.Calls[i], look.Id + ": Attach args (body root | name | HeadAnchor)");

                // recipe well-formedness: same checks as the presenter tests + deterministic rebuild
                CharacterRecipe recipe = pc.Recipe;
                Check.Equal(0, recipe.Validate().Count, look.Id + ": recipe validates (parts + palette + scales)");
                Check.Equal(CharacterArchetype.Customer, recipe.Archetype, look.Id + ": Customer archetype");
                Check.Equal(look.Seed, recipe.Seed, look.Id + ": seed");
                Check.True(recipe.Palette.IsValid(), look.Id + ": palette valid");
                CharacterRecipe rebuilt = NpcCharacterPresenter.BuildCustomRecipe(CharacterArchetype.Customer, look.Seed, displayName, look.Height);
                Check.True(recipe.SameAs(rebuilt), look.Id + ": recipe == BuildCustomRecipe (deterministic)");
                CharacterRecipe rebuildAgain = presenter.BuildRecipe();
                Check.True(rebuilt.SameAs(rebuildAgain), look.Id + ": BuildRecipe is repeatable");

                // distinctness: full look signature unique across the 26
                string sig = LookSignature(pc);
                Check.True(signatures.Add(sig), look.Id + ": look signature unique (" + sig + ")");
                Check.True(seeds.Add(look.Seed), look.Id + ": seed unique");
                heights.Add(look.Height.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));

                int palIndex = -1;
                for (int p = 0; p < CharacterPresets.CustomerPalettes.Length; p++)
                {
                    CharacterPalette pal = CharacterPresets.CustomerPalettes[p];
                    if (pal.skin == recipe.Palette.skin && pal.top == recipe.Palette.top && pal.bottom == recipe.Palette.bottom && pal.hair == recipe.Palette.hair) palIndex = p;
                }
                Check.True(palIndex >= 0, look.Id + ": maps to a customer palette set");
                paletteIndexPerIndex[i] = palIndex;
                palettePerIndex[i] = look.ModelKey + "|" + palIndex;
                prevAdjacent[i] = look.ModelKey + "|" + palIndex + "|" + look.Height.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
            }

            Check.Equal(26, signatures.Count, "26 distinct look signatures");
            Check.Equal(26, seeds.Count, "26 distinct seeds");
            Check.Equal(13, even, "13 CustomerA recruits");
            Check.Equal(13, odd, "13 CustomerB recruits");
            for (int i = 1; i < 26; i++)
            {
                Check.False(palettePerIndex[i] == palettePerIndex[i - 1], "adjacent lieutenants " + i + " and " + (i + 1) + " differ in model+palette");
                Check.False(prevAdjacent[i] == prevAdjacent[i - 1], "adjacent lieutenants " + i + " and " + (i + 1) + " differ in model+palette+height");
            }
            // each 6-lieutenant block (one full archetype round-robin) uses 6 different palette sets
            for (int block = 0; block < 4; block++)
            {
                HashSet<int> pals = new HashSet<int>();
                for (int k = 0; k < 6; k++) pals.Add(paletteIndexPerIndex[block * 6 + k]);
                Check.Equal(6, pals.Count, "block " + (block + 1) + " (lt_0" + (block * 6 + 1) + "..) uses 6 distinct palette sets");
            }
            // palette spread over all 9 customer sets
            HashSet<int> allPals = new HashSet<int>();
            for (int i = 0; i < 26; i++) allPals.Add(paletteIndexPerIndex[i]);
            Check.Equal(9, allPals.Count, "all 9 customer palette sets appear across the 26");
            // all 26 heights together are varied (at least 10 distinct values)
            Check.True(heights.Count >= 10, "heights varied: " + heights.Count + " distinct values across the 26");
            Console.WriteLine("  lieutenants built: 26 valid, 26 distinct looks, " + heights.Count + " distinct heights, 9 palette sets");
        }

        [Test]
        private void LieutenantLibrary_SpawnsThroughProceduralFallback_WhenNoModelsRegistered()
        {
            if (!JsonFound) return;
            Reset(true);
            // no customer models registered: the look still produces a valid character (procedural fallback)
            for (int i = 0; i < 26; i += 5)
            {
                LieutenantLook look;
                Check.True(LieutenantVisualLibrary.TryGet(i, out look), "TryGet " + i);
                GameObject root = new GameObject("LtRoot_" + look.Id);
                root.SetActive(false);
                NpcCharacterPresenter presenter = root.AddComponent<NpcCharacterPresenter>();
                Check.True(LieutenantVisualLibrary.Apply(presenter, i, "Lt " + look.Id), "Apply " + i);
                ProceduralCharacter pc = presenter.EnsureCharacter();
                Check.NotNull(pc, look.Id + ": fallback character built via presenter.EnsureCharacter()");
                root.SetActive(true);
                Check.True(ReferenceEquals(pc, presenter.Character), look.Id + ": presenter.Character exposes the built character");
                Check.False(pc.UsesModel, look.Id + ": procedural fallback without models");
                Check.Equal(look.ModelKey, pc.ModelKey, look.Id + ": ModelKey still from seed parity");
                Check.Equal("Lt " + look.Id, pc.DisplayName, look.Id + ": name");
                Check.Equal(2, pc.Renderers.Length, look.Id + ": fallback body + head renderers");
                Check.NotNull(pc.gameObject.GetComponent<MeshFilter>().sharedMesh, look.Id + ": procedural mesh present");
                Check.InRange(pc.Height, look.Height - 1e-3f, look.Height + 1e-3f, look.Id + ": fallback height");
            }
        }
    }
}
