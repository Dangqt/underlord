// L8 "Nemesis" (Leap 2): 6 rival-boss presentation looks — Resources/Characters/nemeses.json +
// NemesisVisualLibrary (loaded with Resources.Load<TextAsset> + JsonUtility; the harness stubs
// JsonUtility.FromJson with MiniJson, so the REAL library code parses the REAL JSON here).
// Same pattern as LieutenantVisualTests.cs: every look is applied to NpcCharacterPresenter
// custom-recipe mode and built through the real CharacterAssembler / ProceduralCharacter path with
// fake limbed CustomerA/CustomerB models.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Underlord.Gameplay;
using Underlord.Gameplay.Characters;
using Underlord.Gameplay.Characters.Nameplates;

namespace Underlord.CharacterVerifier
{
    public class NemesisVisualTests
    {
        private const string ResourcePath = "Characters/nemeses";
        private const string RelativeJsonPath = "Assets/_Project/Resources/Characters/nemeses.json";
        private const string LieutenantsRelativePath = "Assets/_Project/Resources/Characters/lieutenants.json";

        // Core order is 1:1 with the index (no round-robin): nem_01 kingpin ... nem_06 heiress.
        private static readonly string[] Archetypes = { "kingpin", "fixer", "butcher", "ghost", "warden", "heiress" };
        // design height bands per archetype (docs/art/characters/nemeses.md)
        private static readonly float[] BandMin = { 1.86f, 1.72f, 1.88f, 1.62f, 1.82f, 1.66f };
        private static readonly float[] BandMax = { 1.94f, 1.80f, 1.94f, 1.72f, 1.90f, 1.76f };
        // preset seed 0 + Leap 1 recruit picks (5/12/14/25/41); lieutenant seeds are read from lieutenants.json
        private static readonly int[] ForbiddenSeeds = { 0, 5, 12, 14, 25, 41 };

        private static string _jsonText;
        private static string _lieutenantsText;
        private static bool _probed;

        private static void ProbeJson()
        {
            if (_probed) return;
            _probed = true;
            string found = FindFile(RelativeJsonPath);
            if (found == null)
            {
                Console.WriteLine("  [nemeses] " + RelativeJsonPath + " not found (searched up from cwd and app base) - JSON tests skipped");
                return;
            }
            _jsonText = File.ReadAllText(found);
            string lt = FindFile(LieutenantsRelativePath);
            _lieutenantsText = lt != null ? File.ReadAllText(lt) : null;
            Console.WriteLine("  [nemeses] loaded " + RelativeJsonPath + " (" + _jsonText.Length + " bytes)");
        }

        private static string JsonText { get { ProbeJson(); return _jsonText; } }
        private static bool JsonFound { get { ProbeJson(); return _jsonText != null; } }

        private static string FindFile(string relative)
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
                    string direct = Path.Combine(dir.FullName, relative.Replace('/', Path.DirectorySeparatorChar));
                    if (File.Exists(direct)) return direct;
                    string underGame = Path.Combine(dir.FullName, "game", relative.Replace('/', Path.DirectorySeparatorChar));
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
            NemesisVisualLibrary.ResetCache();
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

        private static HashSet<int> LieutenantSeeds()
        {
            HashSet<int> seeds = new HashSet<int>();
            if (!string.IsNullOrEmpty(_lieutenantsText))
            {
                JsonObject root = MiniJson.Parse(_lieutenantsText) as JsonObject;
                List<object> list = root != null ? root["lieutenants"] as List<object> : null;
                if (list != null)
                {
                    for (int i = 0; i < list.Count; i++)
                    {
                        JsonObject e = list[i] as JsonObject;
                        if (e != null && e.Has("seed")) seeds.Add((int)(double)e["seed"]);
                    }
                }
            }
            return seeds;
        }

        // ---------------------------------------------------------------------------------------------
        //  1. the JSON file itself (contract check with the harness' own MiniJson reader)
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void NemesisJson_Contract_6Entries_IdsArchetypesUniqueSeedsHeights()
        {
            if (!JsonFound)
            {
                Console.WriteLine("  [nemeses] JSON missing - NemesisJson_Contract skipped");
                return;
            }
            JsonObject root = MiniJson.Parse(JsonText) as JsonObject;
            Check.NotNull(root, "nemeses.json root is an object");
            Check.True(root.Has("count"), "has count");
            Check.Equal(6, (int)(double)root["count"], "count == 6");
            List<object> list = root["nemeses"] as List<object>;
            Check.NotNull(list, "nemeses array");
            Check.Equal(6, list.Count, "6 nemesis entries");

            HashSet<int> lieutenantSeeds = LieutenantSeeds();
            Check.Equal(26, lieutenantSeeds.Count, "lieutenants.json loaded for the seed-collision check (26 seeds)");

            HashSet<int> seeds = new HashSet<int>();
            HashSet<string> ids = new HashSet<string>();
            int even = 0, odd = 0;
            for (int i = 0; i < 6; i++)
            {
                JsonObject e = list[i] as JsonObject;
                Check.NotNull(e, "entry " + i + " is an object");
                string id = e["id"] as string;
                string arch = e["archetype"] as string;
                int seed = (int)(double)e["seed"];
                float height = (float)(double)e["height"];
                Check.Equal(0d, (double)e["yawOffset"], "entry " + i + " yawOffset 0");

                string expectedId = "nem_" + (i + 1).ToString("00", System.Globalization.CultureInfo.InvariantCulture);
                Check.Equal(expectedId, id, "id at position " + i);
                Check.True(ids.Add(id), "id " + id + " unique");
                Check.Equal(Archetypes[i], arch, "archetype at " + id + " == Core order (kingpin, fixer, butcher, ghost, warden, heiress)");

                Check.True(seeds.Add(seed), "seed " + seed + " unique (" + id + ")");
                Check.False(Array.IndexOf(ForbiddenSeeds, seed) >= 0, "seed " + seed + " (" + id + ") avoids preset 0 and the recruit seeds 5/12/14/25/41");
                Check.False(lieutenantSeeds.Contains(seed), "seed " + seed + " (" + id + ") does not collide with a lieutenant seed");
                if ((seed & 1) == 0) even++; else odd++;

                Check.InRange(height, 1.58f, 1.94f, "height of " + id + " inside 1.58-1.94");
                Check.InRange(height, BandMin[i], BandMax[i], "height of " + id + " (" + arch + ") inside its archetype band " + BandMin[i] + "-" + BandMax[i]);
            }
            Check.Equal(3, even, "3 even seeds (CustomerA model)");
            Check.Equal(3, odd, "3 odd seeds (CustomerB model)");
            // the brief's picks: kingpin + butcher on CustomerA (even), ghost + heiress on CustomerB (odd)
            Check.Equal(0, ((int)(double)((JsonObject)list[0])["seed"]) & 1, "kingpin (nem_01) on CustomerA");
            Check.Equal(0, ((int)(double)((JsonObject)list[2])["seed"]) & 1, "butcher (nem_03) on CustomerA");
            Check.Equal(1, ((int)(double)((JsonObject)list[3])["seed"]) & 1, "ghost (nem_04) on CustomerB");
            Check.Equal(1, ((int)(double)((JsonObject)list[5])["seed"]) & 1, "heiress (nem_06) on CustomerB");
            Console.WriteLine("  nemeses: 6 entries, seeds 6 distinct (no lieutenant/recruit/preset collision), parity A/B " + even + "/" + odd);
        }

        // ---------------------------------------------------------------------------------------------
        //  2. library loading through Resources + JsonUtility (stubbed) on the real JSON
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void NemesisLibrary_LoadsJson_ExposesAll6Looks()
        {
            if (!JsonFound) return;
            Reset(true);
            Check.Equal(6, NemesisVisualLibrary.Count, "Count 6");
            Check.True(NemesisVisualLibrary.LoadedFromJson, "loaded from the JSON asset");
            Check.Equal(0, CountWarnings("NemesisVisualLibrary"), "no load warning when the JSON is present");
            Check.Equal(6, NemesisVisualLibrary.ExpectedCount, "ExpectedCount 6");
            Check.Equal(6, NemesisVisualLibrary.ArchetypeCount, "ArchetypeCount 6");
            Check.Equal(6, NemesisVisualLibrary.Archetypes.Length, "6 archetype labels");
            for (int a = 0; a < 6; a++) Check.Equal(Archetypes[a], NemesisVisualLibrary.Archetypes[a], "Archetypes[" + a + "]");
            Check.Equal("Characters/nemeses", NemesisVisualLibrary.ResourcePath, "ResourcePath");

            JsonObject root = MiniJson.Parse(JsonText) as JsonObject;
            List<object> list = root["nemeses"] as List<object>;
            HashSet<int> seeds = new HashSet<int>();
            HashSet<string> paletteLabels = new HashSet<string>();
            for (int i = 0; i < 6; i++)
            {
                JsonObject e = list[i] as JsonObject;
                LieutenantLook look;
                Check.True(NemesisVisualLibrary.TryGet(i, out look), "TryGet(" + i + ")");
                Check.Equal(i, look.Index, "look.Index");
                Check.Equal((string)e["id"], look.Id, "look.Id at " + i);
                Check.Equal((string)e["archetype"], look.Archetype, "look.Archetype at " + i);
                Check.Equal((int)(double)e["seed"], look.Seed, "look.Seed at " + i);
                Check.Equal((float)(double)e["height"], look.Height, "look.Height at " + i);
                Check.Equal((float)(double)e["yawOffset"], look.YawOffset, "look.YawOffset at " + i);
                Check.Equal(Archetypes[i], look.Archetype, "archetype 1:1 at index " + i);
                Check.Equal("nem_" + (i + 1).ToString("00", System.Globalization.CultureInfo.InvariantCulture), look.Id, "id at index " + i);
                string expectedModel = (look.Seed & 1) == 0 ? "CustomerA" : "CustomerB";
                Check.Equal(expectedModel, look.ModelKey, "ModelKey from seed parity for " + look.Id);
                Check.True(seeds.Add(look.Seed), "seed distinct in library view");
                Check.InRange(look.Height, BandMin[i], BandMax[i], "height in archetype band for " + look.Id);

                Check.Equal(look.Id, NemesisVisualLibrary.IdFor(i), "IdFor(" + i + ")");
                Check.Equal(i, NemesisVisualLibrary.IndexOfId(look.Id), "IndexOfId(" + look.Id + ")");
                Check.Equal(look.Archetype, NemesisVisualLibrary.ArchetypeFor(i), "ArchetypeFor(" + i + ")");
                Check.Equal(look.Seed, NemesisVisualLibrary.SeedFor(i), "SeedFor(" + i + ")");
                Check.Equal(look.Height, NemesisVisualLibrary.HeightFor(i), "HeightFor(" + i + ")");
                Check.Equal(look.YawOffset, NemesisVisualLibrary.YawOffsetFor(i), "YawOffsetFor(" + i + ")");

                LieutenantLook byId;
                Check.True(NemesisVisualLibrary.TryGetById(look.Id, out byId), "TryGetById(" + look.Id + ")");
                Check.Equal(look.Id, byId.Id, "byId.Id");
                Check.Equal(look.Seed, byId.Seed, "byId.Seed");
                Check.Equal(look.Height, byId.Height, "byId.Height");
                Check.Equal(i, byId.Index, "byId.Index");

                // the shared LieutenantLook palette label matches the seeded customer palette set
                CharacterRecipe recipe = CharacterRecipeGenerator.Customer(look.Seed);
                int paletteIndex = -1;
                for (int p = 0; p < CharacterPresets.CustomerPalettes.Length; p++)
                {
                    CharacterPalette pal = CharacterPresets.CustomerPalettes[p];
                    if (pal.skin == recipe.Palette.skin && pal.top == recipe.Palette.top && pal.bottom == recipe.Palette.bottom && pal.hair == recipe.Palette.hair) paletteIndex = p;
                }
                Check.True(paletteIndex >= 0, "seed " + look.Seed + " maps to a customer palette set");
                Check.Equal(CharacterPresets.CustomerPaletteLabels[paletteIndex], look.PaletteLabel, "look.PaletteLabel for " + look.Id);
                paletteLabels.Add(look.PaletteLabel);
            }
            Check.Equal(6, paletteLabels.Count, "6 different customer palette sets (one per boss)");

            LieutenantLook none;
            Check.False(NemesisVisualLibrary.TryGet(-1, out none), "TryGet(-1) false");
            Check.False(NemesisVisualLibrary.TryGet(6, out none), "TryGet(6) false");
            Check.False(NemesisVisualLibrary.TryGet(99, out none), "TryGet(99) false");
            Check.False(NemesisVisualLibrary.TryGetById("nem_00", out none), "TryGetById(nem_00) false");
            Check.False(NemesisVisualLibrary.TryGetById("nem_07", out none), "TryGetById(nem_07) false");
            Check.False(NemesisVisualLibrary.TryGetById("lt_01", out none), "TryGetById(lt_01) false (lieutenant ids are not nemesis ids)");
            Check.False(NemesisVisualLibrary.TryGetById(null, out none), "TryGetById(null) false");
            Check.False(NemesisVisualLibrary.TryGetById("", out none), "TryGetById('') false");
            Check.Equal(-1, NemesisVisualLibrary.IndexOfId("nem_99"), "IndexOfId unknown -1");
            Check.Equal(-1, NemesisVisualLibrary.IndexOfId(null), "IndexOfId null -1");
            Check.Equal("nem_07", NemesisVisualLibrary.IdFor(6), "IdFor is a pure formatter");
            Check.Equal(Archetypes[2], NemesisVisualLibrary.ArchetypeFor(8), "ArchetypeFor out of range wraps the 6 archetypes (8 % 6 = 2)");

            // the two libraries are independent (loading nemeses does not load the lieutenant JSON)
            Check.False(LieutenantVisualLibrary.LoadedFromJson, "lieutenant library not loaded by the nemesis library (separate Resources path)");
        }

        [Test]
        private void NemesisLibrary_MissingOrBrokenJson_UsesDeterministicFallback_NoThrow()
        {
            HashSet<int> lieutenantSeeds = LieutenantSeeds();

            // (a) no JSON asset at all
            Reset(false);
            Check.Equal(6, NemesisVisualLibrary.Count, "fallback Count 6");
            Check.False(NemesisVisualLibrary.LoadedFromJson, "fallback in use");
            Check.Equal(1, CountWarnings("NemesisVisualLibrary"), "one load warning");
            Check.True(CountWarnings("Characters/nemeses") >= 1, "warning names the missing asset");
            Check.Equal(6, NemesisVisualLibrary.Count, "Count again does not warn twice");
            Check.Equal(1, CountWarnings("NemesisVisualLibrary"), "still one warning");

            HashSet<int> seeds = new HashSet<int>();
            HashSet<string> ids = new HashSet<string>();
            int even = 0, odd = 0;
            for (int i = 0; i < 6; i++)
            {
                LieutenantLook look;
                Check.True(NemesisVisualLibrary.TryGet(i, out look), "fallback TryGet(" + i + ")");
                Check.Equal(i, look.Index, "fallback Index");
                Check.Equal("nem_" + (i + 1).ToString("00", System.Globalization.CultureInfo.InvariantCulture), look.Id, "fallback Id");
                Check.Equal(Archetypes[i], look.Archetype, "fallback archetype 1:1");
                Check.True(seeds.Add(look.Seed), "fallback seeds distinct (" + look.Id + ")");
                Check.True(ids.Add(look.Id), "fallback ids distinct");
                Check.False(Array.IndexOf(ForbiddenSeeds, look.Seed) >= 0, "fallback seed avoids preset/recruit seeds");
                Check.False(lieutenantSeeds.Contains(look.Seed), "fallback seed avoids lieutenant seeds");
                Check.InRange(look.Height, 1.50f, 1.95f, "fallback height inside the presenter clamp range");
                Check.InRange(look.Height, BandMin[i], BandMax[i], "fallback height inside the archetype band");
                Check.Equal(0f, look.YawOffset, "fallback yawOffset 0");
                if ((look.Seed & 1) == 0) even++; else odd++;
            }
            Check.Equal(3, even, "fallback parity 3 even");
            Check.Equal(3, odd, "fallback parity 3 odd");
            Check.Equal(401, NemesisVisualLibrary.SeedFor(0), "fallback seed 0 = 401 (deterministic)");
            Check.Equal(401 + 3 * 5, NemesisVisualLibrary.SeedFor(5), "fallback seed 5 = 401 + 3*5 = 416");
            Check.Equal(1.92f, NemesisVisualLibrary.HeightFor(2), "fallback height 2 (butcher) = 1.92");

            // the fallback still drives a presenter
            NpcCharacterPresenter p = NewInactivePresenter("FallbackNem");
            Check.True(NemesisVisualLibrary.Apply(p, 2, "The Butcher"), "Apply works on the fallback table");
            Check.Equal(401 + 3 * 2, p.CustomSeed, "fallback seed applied");
            Check.Equal("The Butcher", p.CustomDisplayName, "fallback display name applied");
            Check.Equal(1.92f, p.CustomHeight, "fallback height applied");

            // (b) broken JSON text -> fallback, warning, no exception
            Reset(false);
            Resources.Register(ResourcePath, new TextAsset("{ this is not json"));
            Check.Equal(6, NemesisVisualLibrary.Count, "broken JSON -> fallback Count 6");
            Check.False(NemesisVisualLibrary.LoadedFromJson, "broken JSON not marked loaded");
            Check.Equal(1, CountWarnings("could not parse") + CountWarnings("no nemeses"), "broken JSON warns once");
            Check.Equal(401, NemesisVisualLibrary.SeedFor(0), "broken JSON -> fallback seeds");

            // (c) valid JSON with an empty list -> fallback
            Reset(false);
            Resources.Register(ResourcePath, new TextAsset("{ \"count\": 0, \"nemeses\": [] }"));
            Check.Equal(6, NemesisVisualLibrary.Count, "empty nemeses -> fallback Count 6");
            Check.False(NemesisVisualLibrary.LoadedFromJson, "empty nemeses not marked loaded");
            Check.Equal(1, CountWarnings("NemesisVisualLibrary"), "empty nemeses warns once");

            // (d) a JSON with a shorter list loads that list as-is (height clamp 1.50-1.95, 0 -> fallback height)
            Reset(false);
            Resources.Register(ResourcePath, new TextAsset("{ \"count\": 2, \"nemeses\": [ { \"id\": \"nem_01\", \"archetype\": \"kingpin\", \"seed\": 501, \"height\": 3.5, \"yawOffset\": 12 }, { \"id\": \"nem_02\", \"archetype\": \"fixer\", \"seed\": 502, \"height\": 0, \"yawOffset\": 0 } ] }"));
            Check.Equal(2, NemesisVisualLibrary.Count, "short JSON -> 2 looks");
            Check.True(NemesisVisualLibrary.LoadedFromJson, "short JSON loaded");
            LieutenantLook l0, l1;
            Check.True(NemesisVisualLibrary.TryGet(0, out l0), "short TryGet(0)");
            Check.Equal(501, l0.Seed, "short seed");
            Check.InRange(l0.Height, 1.95f, 1.95f, "height above 1.95 is clamped on load");
            Check.Equal(12f, l0.YawOffset, "yawOffset loaded");
            Check.True(NemesisVisualLibrary.TryGet(1, out l1), "short TryGet(1)");
            Check.InRange(l1.Height, 1.76f, 1.76f, "0 height falls back to the archetype fallback height (fixer 1.76) on load");
            Check.False(NemesisVisualLibrary.TryGet(2, out l1), "short TryGet(2) false");

            // (e) and the real table loads again after a reset (when the JSON file is present in this run)
            if (JsonFound)
            {
                Reset(true);
                Check.True(NemesisVisualLibrary.LoadedFromJson, "real JSON loads after fallback");
                Check.Equal(6, NemesisVisualLibrary.Count, "Count 6 from JSON");
                Check.Equal(0, CountWarnings("NemesisVisualLibrary"), "no warnings after the real JSON loads");
            }
        }

        // ---------------------------------------------------------------------------------------------
        //  3. Apply — pure field mapping
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void NemesisLibrary_Apply_SetsPresenterCustomFields_ForAll6()
        {
            if (!JsonFound) return;
            Reset(true);
            for (int i = 0; i < 6; i++)
            {
                LieutenantLook look;
                Check.True(NemesisVisualLibrary.TryGet(i, out look), "TryGet " + i);
                NpcCharacterPresenter presenter = NewInactivePresenter("Nem_" + look.Id);
                string displayName = "Boss " + look.Id;
                Check.True(NemesisVisualLibrary.Apply(presenter, i, displayName), "Apply(" + i + ") returns true");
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
        private void NemesisLibrary_ApplyById_And_OutOfRangeWarns()
        {
            if (!JsonFound) return;
            Reset(true);

            NpcCharacterPresenter p = NewInactivePresenter("ByIdNem");
            Check.True(NemesisVisualLibrary.ApplyById(p, "nem_03", "The Butcher"), "ApplyById(nem_03) true");
            LieutenantLook look;
            Check.True(NemesisVisualLibrary.TryGet(2, out look), "TryGet(2)");
            Check.Equal("butcher", look.Archetype, "nem_03 = butcher");
            Check.Equal(look.Seed, p.CustomSeed, "ApplyById applied index 2's seed");
            Check.Equal(look.Height, p.CustomHeight, "ApplyById applied index 2's height");
            Check.Equal("The Butcher", p.CustomDisplayName, "ApplyById display name");
            Check.True(p.UseCustomRecipe, "ApplyById switches to custom mode");

            // failures: false + one warning each, presenter untouched
            Reset(true);
            NpcCharacterPresenter fresh = NewInactivePresenter("FreshNem");
            Check.False(NemesisVisualLibrary.Apply(null, 0, "x"), "Apply(null) false");
            Check.Equal(1, Debug.Warnings.Count, "Apply(null) warns once");
            Check.False(NemesisVisualLibrary.Apply(fresh, -1, "x"), "Apply(-1) false");
            Check.False(NemesisVisualLibrary.Apply(fresh, 6, "x"), "Apply(6) false");
            Check.False(NemesisVisualLibrary.Apply(fresh, 99, "x"), "Apply(99) false");
            Check.Equal(4, Debug.Warnings.Count, "each bad index warns");
            Check.True(Debug.Warnings[1].IndexOf("index -1") >= 0, "warning names the bad index (-1)");
            Check.True(Debug.Warnings[2].IndexOf("index 6") >= 0, "warning names the bad index (6)");
            Check.False(fresh.UseCustomRecipe, "failed Apply leaves the presenter in preset mode");
            Check.Equal(0, fresh.CustomSeed, "failed Apply leaves customSeed untouched");
            Check.Equal(null, fresh.Character, "failed Apply builds nothing");

            Check.False(NemesisVisualLibrary.ApplyById(null, "nem_01", "x"), "ApplyById(null presenter) false");
            Check.False(NemesisVisualLibrary.ApplyById(fresh, "nem_99", "x"), "ApplyById unknown id false");
            Check.False(NemesisVisualLibrary.ApplyById(fresh, "lt_01", "x"), "ApplyById lieutenant id false");
            Check.False(NemesisVisualLibrary.ApplyById(fresh, null, "x"), "ApplyById(null id) false");
            Check.Equal(8, Debug.Warnings.Count, "each failed ApplyById warns once");
            Check.False(fresh.UseCustomRecipe, "still preset mode after failed ApplyById calls");

            // blank display name keeps the generated customer name
            NpcCharacterPresenter blank = NewInactivePresenter("BlankNem");
            Check.True(NemesisVisualLibrary.Apply(blank, 4, null), "Apply with null name true");
            Check.Equal(string.Empty, blank.CustomDisplayName, "null name stored as empty");
            Check.Equal(CharacterRecipeGenerator.Customer(NemesisVisualLibrary.SeedFor(4)).DisplayName, blank.BuildRecipe().DisplayName, "blank name keeps the generated customer name");
        }

        // ---------------------------------------------------------------------------------------------
        //  4. the 6 recipes through the real presenter -> spawn code path
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void NemesisLibrary_6Characters_BuildValidDistinctDeterministicModels()
        {
            if (!JsonFound) return;
            Reset(true);
            Resources.Register("Characters/CustomerA", MakeLimbedModel("CustomerA"));
            Resources.Register("Characters/CustomerB", MakeLimbedModel("CustomerB"));
            CharacterModelLibrary.ResetCache();

            string[] bossNames = { "Don Vito", "The Fixer", "The Butcher", "Ghost", "The Warden", "Lady Ash" };
            HashSet<string> signatures = new HashSet<string>();
            HashSet<int> seeds = new HashSet<int>();
            HashSet<int> paletteSet = new HashSet<int>();
            HashSet<int> heights = new HashSet<int>();
            int even = 0, odd = 0;

            for (int i = 0; i < 6; i++)
            {
                LieutenantLook look;
                Check.True(NemesisVisualLibrary.TryGet(i, out look), "TryGet " + i);
                string displayName = bossNames[i];

                GameObject root = new GameObject("BossRoot_" + look.Id);
                root.transform.position = new Vector3(i * 2f, 0f, 0f);
                root.SetActive(false);
                NpcCharacterPresenter presenter = root.AddComponent<NpcCharacterPresenter>();
                Check.True(NemesisVisualLibrary.ApplyById(presenter, look.Id, displayName), "ApplyById(" + look.Id + ")");
                // EditMode does not run Awake on activation, so build through the presenter's public hook (the
                // same method Awake calls in play mode); the stub's SetActive(true) afterwards also exercises
                // Awake -> EnsureCharacter idempotency (same character, no second build / nameplate).
                ProceduralCharacter pc = presenter.EnsureCharacter();
                Check.NotNull(pc, look.Id + ": character built via presenter.EnsureCharacter()");
                Check.True(ReferenceEquals(pc, presenter.Character), look.Id + ": presenter.Character exposes the built character");
                root.SetActive(true);
                Check.True(ReferenceEquals(pc, presenter.Character), look.Id + ": raising Awake after EnsureCharacter reuses the same character");
                Check.Equal(displayName, pc.DisplayName, look.Id + ": DisplayName = Core boss name");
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
                Check.InRange(model.localScale.x, expectedScale - 1e-3f, expectedScale + 1e-3f, look.Id + ": model scale follows the boss height");

                CharacterNameplate[] plates = pc.gameObject.GetComponentsInChildren<CharacterNameplate>(true);
                Check.Equal(1, plates.Length, look.Id + ": one nameplate");
                Check.Equal(displayName, plates[0].DisplayText, look.Id + ": nameplate text = Core boss name passed to ApplyById");
                Check.Equal(pc.gameObject.name + "|" + displayName + "|HeadAnchor", NameplateAttacher.Calls[i], look.Id + ": Attach args (body root | name | HeadAnchor)");

                // recipe well-formedness: same checks as the presenter tests + deterministic rebuild
                CharacterRecipe recipe = pc.Recipe;
                Check.Equal(0, recipe.Validate().Count, look.Id + ": recipe validates (parts + palette + scales)");
                Check.Equal(CharacterArchetype.Customer, recipe.Archetype, look.Id + ": Customer archetype");
                Check.Equal(look.Seed, recipe.Seed, look.Id + ": seed");
                Check.True(recipe.Palette.IsValid(), look.Id + ": palette valid");
                CharacterRecipe rebuilt = NpcCharacterPresenter.BuildCustomRecipe(CharacterArchetype.Customer, look.Seed, displayName, look.Height);
                Check.True(recipe.SameAs(rebuilt), look.Id + ": recipe == BuildCustomRecipe (deterministic)");
                Check.True(rebuilt.SameAs(presenter.BuildRecipe()), look.Id + ": BuildRecipe is repeatable");

                // distinctness: full look signature unique across the 6 bosses
                string sig = LookSignature(pc);
                Check.True(signatures.Add(sig), look.Id + ": look signature unique (" + sig + ")");
                Check.True(seeds.Add(look.Seed), look.Id + ": seed unique");
                heights.Add((int)Math.Round(look.Height * 100f));
                int palIndex = -1;
                for (int p = 0; p < CharacterPresets.CustomerPalettes.Length; p++)
                {
                    CharacterPalette pal = CharacterPresets.CustomerPalettes[p];
                    if (pal.skin == recipe.Palette.skin && pal.top == recipe.Palette.top && pal.bottom == recipe.Palette.bottom && pal.hair == recipe.Palette.hair) palIndex = p;
                }
                Check.True(palIndex >= 0, look.Id + ": maps to a customer palette set");
                paletteSet.Add(palIndex);
            }
            Check.Equal(6, signatures.Count, "6 distinct look signatures");
            Check.Equal(6, seeds.Count, "6 distinct seeds");
            Check.Equal(6, paletteSet.Count, "6 distinct customer palette sets (one per boss)");
            Check.Equal(6, heights.Count, "6 distinct boss heights");
            Check.Equal(3, even, "3 bosses on the CustomerA model (kingpin, fixer?, butcher - even seeds)");
            Check.Equal(3, odd, "3 bosses on the CustomerB model");
            // expected heights table (kingpin 1.92, fixer 1.75, butcher 1.94, ghost 1.64, warden 1.86, heiress 1.68)
            float[] expectedHeights = { 1.92f, 1.75f, 1.94f, 1.64f, 1.86f, 1.68f };
            for (int i = 0; i < 6; i++) Check.InRange(NemesisVisualLibrary.HeightFor(i), expectedHeights[i] - 1e-3f, expectedHeights[i] + 1e-3f, "documented height for " + NemesisVisualLibrary.IdFor(i));
            Console.WriteLine("  nemeses built: 6 valid, 6 distinct looks, 6 distinct palette sets, heights " + string.Join(",", new List<int>(heights).ConvertAll(delegate (int h) { return (h / 100f).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture); }).ToArray()));
        }

        [Test]
        private void NemesisLibrary_SpawnsThroughProceduralFallback_WhenNoModelsRegistered()
        {
            if (!JsonFound) return;
            Reset(true);
            // no customer models registered: the look still produces a valid character (procedural fallback)
            for (int i = 0; i < 6; i++)
            {
                LieutenantLook look;
                Check.True(NemesisVisualLibrary.TryGet(i, out look), "TryGet " + i);
                GameObject root = new GameObject("BossRoot_" + look.Id);
                root.SetActive(false);
                NpcCharacterPresenter presenter = root.AddComponent<NpcCharacterPresenter>();
                Check.True(NemesisVisualLibrary.Apply(presenter, i, "Boss " + look.Id), "Apply " + i);
                ProceduralCharacter pc = presenter.EnsureCharacter();
                Check.NotNull(pc, look.Id + ": fallback character built via presenter.EnsureCharacter()");
                root.SetActive(true);
                Check.True(ReferenceEquals(pc, presenter.Character), look.Id + ": presenter.Character exposes the built character");
                Check.False(pc.UsesModel, look.Id + ": procedural fallback without models");
                Check.Equal(look.ModelKey, pc.ModelKey, look.Id + ": ModelKey still from seed parity");
                Check.Equal("Boss " + look.Id, pc.DisplayName, look.Id + ": name");
                Check.Equal(2, pc.Renderers.Length, look.Id + ": fallback body + head renderers");
                Check.NotNull(pc.gameObject.GetComponent<MeshFilter>().sharedMesh, look.Id + ": procedural mesh present");
                Check.InRange(pc.Height, look.Height - 1e-3f, look.Height + 1e-3f, look.Id + ": fallback height");
            }
        }
    }
}
