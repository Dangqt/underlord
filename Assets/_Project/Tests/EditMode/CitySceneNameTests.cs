using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// T-17 — F1 travel unlock: the seeder (Scripts/Core/Unity/Editor/CoreDataSeeder.cs) must give
    /// every corridor city a real scene name matching the scene files under
    /// Assets/_Project/Scenes (City_Millport, City_St_Jude, City_Timberline, City_Cedar_Crest,
    /// City_Caldera, City_New_York; Ashford / Red Mesa keep City_Ashford / City_B).
    ///
    /// The pure part scans the seeder source text (the CoreVerifier compiles no Unity editor
    /// code) — every one of the 8 cities has a non-empty, unique sceneName and the six F1 cities
    /// carry the exact names. Under UNITY_EDITOR the same test also checks that each named scene
    /// file exists on disk (Assets/_Project/Scenes/&lt;sceneName&gt;.unity).
    /// </summary>
    [TestFixture]
    public class CitySceneNameTests
    {
        private static readonly string[] ExpectedCityIds =
        {
            "ashford", "city_b", "millport", "st_jude", "timberline", "cedar_crest", "caldera", "new_york"
        };

        private static readonly string[] ExpectedSceneNames =
        {
            "City_Ashford", "City_B", "City_Millport", "City_St_Jude", "City_Timberline", "City_Cedar_Crest", "City_Caldera", "City_New_York"
        };

        private static string FindSeederPath()
        {
            List<string> roots = new List<string>();
            roots.Add(AppContext.BaseDirectory);
            try
            {
                roots.Add(Directory.GetCurrentDirectory());
            }
            catch (Exception)
            {
            }
            for (int r = 0; r < roots.Count; r++)
            {
                string dir = roots[r];
                for (int depth = 0; depth < 10 && !string.IsNullOrEmpty(dir); depth++)
                {
                    string candidate = Path.Combine(dir, "Assets", "_Project", "Scripts", "Core", "Unity", "Editor", "CoreDataSeeder.cs");
                    if (File.Exists(candidate)) return candidate;
                    candidate = Path.Combine(dir, "game", "Assets", "_Project", "Scripts", "Core", "Unity", "Editor", "CoreDataSeeder.cs");
                    if (File.Exists(candidate)) return candidate;
                    DirectoryInfo parent = Directory.GetParent(dir);
                    if (parent == null) break;
                    dir = parent.FullName;
                }
            }
            return null;
        }

        /// <summary>cityId -> sceneName as written in the seeder (variable.id = "id" ... variable.sceneName = "scene").</summary>
        private static Dictionary<string, string> ReadSeededSceneNames(out int cityCount)
        {
            string path = FindSeederPath();
            Assert.IsNotNull(path, "CoreDataSeeder.cs not found from " + AppContext.BaseDirectory);
            string text = File.ReadAllText(path);
            Dictionary<string, string> map = new Dictionary<string, string>();
            MatchCollection ids = Regex.Matches(text, "\\b([A-Za-z_][A-Za-z0-9_]*)\\.id = \"([a-z_0-9]+)\";");
            for (int i = 0; i < ids.Count; i++)
            {
                string variable = ids[i].Groups[1].Value;
                string cityId = ids[i].Groups[2].Value;
                int windowLength = Math.Min(400, text.Length - ids[i].Index);
                string window = text.Substring(ids[i].Index, windowLength);
                Match scene = Regex.Match(window, "\\b" + Regex.Escape(variable) + "\\.sceneName = \"([^\"]*)\";");
                if (!scene.Success) continue;
                map[cityId] = scene.Groups[1].Value;
            }
            cityCount = map.Count;
            return map;
        }

        [Test]
        public void Seeder_AllEightCities_HaveTheRealSceneNames()
        {
            int cityCount;
            Dictionary<string, string> map = ReadSeededSceneNames(out cityCount);
            Assert.AreEqual(8, cityCount, "seeder writes sceneName for exactly the 8 corridor cities");
            map.Remove("ident");
            for (int i = 0; i < ExpectedCityIds.Length; i++)
            {
                string cityId = ExpectedCityIds[i];
                Assert.IsTrue(map.ContainsKey(cityId), "seeder missing sceneName assignment for city '" + cityId + "'");
                Assert.AreEqual(ExpectedSceneNames[i], map[cityId], "sceneName for city '" + cityId + "'");
            }
            // the six F1 cities must no longer be simulated-only
            string[] f1 = { "millport", "st_jude", "timberline", "cedar_crest", "caldera", "new_york" };
            for (int i = 0; i < f1.Length; i++)
            {
                Assert.IsTrue(map.ContainsKey(f1[i]) && map[f1[i]].Length > 0, f1[i] + " must not be simulated-only (sceneName \"\")");
            }
        }

        [Test]
        public void Seeder_SceneNames_AreUniqueAndSceneShaped()
        {
            int cityCount;
            Dictionary<string, string> map = ReadSeededSceneNames(out cityCount);
            map.Remove("ident");
            Dictionary<string, string> seen = new Dictionary<string, string>();
            foreach (KeyValuePair<string, string> pair in map)
            {
                if (pair.Key == "ident") continue;
                string scene = pair.Value ?? "";
                Assert.IsTrue(scene.Length > 0, pair.Key + " sceneName is empty");
                Assert.AreEqual("City_", scene.Substring(0, Math.Min(5, scene.Length)), pair.Key + " sceneName should start with City_");
                string owner;
                seen.TryGetValue(scene, out owner);
                Assert.IsFalse(owner != null, "scene '" + scene + "' is assigned to both " + (owner ?? "") + " and " + pair.Key);
                seen[scene] = pair.Key;
            }
        }

#if UNITY_EDITOR
        [Test]
        public void SeededSceneNames_ExistAsSceneFiles()
        {
            int cityCount;
            Dictionary<string, string> map = ReadSeededSceneNames(out cityCount);
            for (int i = 0; i < ExpectedCityIds.Length; i++)
            {
                string sceneName = map[ExpectedCityIds[i]];
                string scenePath = System.IO.Path.Combine(UnityEngine.Application.dataPath, "_Project", "Scenes", sceneName + ".unity");
                Assert.IsTrue(System.IO.File.Exists(scenePath), "scene file missing for " + ExpectedCityIds[i] + ": " + scenePath);
            }
        }
#endif
    }
}
