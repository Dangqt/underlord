// Character-model manifest fixture for CharacterVerifier: reads
// Assets/_Project/Resources/Characters/character-models.json (the source of truth for the Blender
// models shipped in Resources/Characters: key, height, tris, baked per-role palette) when it can be
// found by walking up from the working directory / app base directory (repo root or game/).
// When it is missing the tests still run and say so on stdout.
using System;
using System.Collections.Generic;
using System.IO;

namespace Underlord.CharacterVerifier
{
    public static class Models
    {
        public const string RelativePath = "Assets/_Project/Resources/Characters/character-models.json";

        public static bool Loaded { get; private set; }
        public static string StatusLine { get; private set; }

        /// <summary>Full path of character-models.json when loaded (null otherwise).</summary>
        public static string FilePath { get; private set; }

        private static JsonObject _root;

        static Models()
        {
            Load();
        }

        public static string[] Keys
        {
            get
            {
                if (_root == null) return new string[0];
                string[] keys = new string[_root.Keys.Count];
                for (int i = 0; i < keys.Length; i++) keys[i] = _root.Keys[i];
                return keys;
            }
        }

        /// <summary>Keys of the 8 NPC / preset models (everything that is not a Char_* playable / bond model).</summary>
        public static string[] BaseKeys
        {
            get
            {
                string[] all = Keys;
                List<string> list = new List<string>();
                for (int i = 0; i < all.Length; i++) if (!all[i].StartsWith("Char_", StringComparison.Ordinal)) list.Add(all[i]);
                return list.ToArray();
            }
        }

        /// <summary>Keys of the Char_* playable + bond models (in manifest order).</summary>
        public static string[] CharKeys
        {
            get
            {
                string[] all = Keys;
                List<string> list = new List<string>();
                for (int i = 0; i < all.Length; i++) if (all[i].StartsWith("Char_", StringComparison.Ordinal)) list.Add(all[i]);
                return list.ToArray();
            }
        }

        /// <summary>Palette role names of a model in manifest order.</summary>
        public static string[] RolesOf(string key)
        {
            JsonObject palette = Model(key)["palette"] as JsonObject;
            if (palette == null) return new string[0];
            string[] roles = new string[palette.Keys.Count];
            for (int i = 0; i < roles.Length; i++) roles[i] = palette.Keys[i];
            return roles;
        }

        /// <summary>Number value of a top-level manifest field of a model ("tris", ...); 0 when absent.</summary>
        public static double Number(string key, string field)
        {
            JsonObject model = Model(key);
            if (!model.Has(field)) return 0d;
            return (double)model[field];
        }

        /// <summary>Raw value (string / JsonObject / List) of a top-level manifest field of a model; null when absent.</summary>
        public static object Raw(string key, string field)
        {
            return Model(key)[field];
        }

        public static bool Has(string key)
        {
            return _root != null && _root.Has(key);
        }

        public static float Height(string key)
        {
            JsonObject model = Model(key);
            return (float)(double)model["height"];
        }

        public static int Tris(string key)
        {
            JsonObject model = Model(key);
            return (int)Math.Round((double)model["tris"]);
        }

        /// <summary>Baked palette hex for a role ("topAccent", "skin", ...); null when the role is absent.</summary>
        public static string PaletteHex(string key, string role)
        {
            JsonObject model = Model(key);
            JsonObject palette = model["palette"] as JsonObject;
            if (palette == null || !palette.Has(role)) return null;
            return palette[role] as string;
        }

        /// <summary>Number of roles in the model's baked manifest palette (Botanist: 19 = 18 + woodDark, ...).</summary>
        public static int PaletteCount(string key)
        {
            JsonObject palette = Model(key)["palette"] as JsonObject;
            return palette == null ? 0 : palette.Keys.Count;
        }

        /// <summary>Manifest part names (split limb meshes) for a model key, e.g. ["LegL","LegR","ArmL","ArmR"]; empty when none.</summary>
        public static string[] PartNames(string key)
        {
            JsonObject model = Model(key);
            List<object> parts = model["parts"] as List<object>;
            if (parts == null) return new string[0];
            List<string> names = new List<string>();
            for (int i = 0; i < parts.Count; i++)
            {
                JsonObject part = parts[i] as JsonObject;
                if (part != null && part["name"] is string) names.Add((string)part["name"]);
            }
            return names.ToArray();
        }

        private static JsonObject Model(string key)
        {
            if (_root == null) throw new InvalidOperationException("character-models.json not loaded");
            JsonObject model = _root[key] as JsonObject;
            if (model == null) throw new ArgumentException("no model '" + key + "' in character-models.json");
            return model;
        }

        private static void Load()
        {
            string found = FindFile();
            if (found == null)
            {
                StatusLine = "  [models] " + RelativePath + " not found (searched up from cwd and app base) - manifest checks use hardcoded goldens only";
                Console.WriteLine(StatusLine);
                return;
            }
            try
            {
                JsonObject root = MiniJson.Parse(File.ReadAllText(found)) as JsonObject;
                if (root == null) throw new FormatException("root is not a JSON object");
                _root = root;
                FilePath = found;
                Loaded = true;
                StatusLine = "  [models] loaded " + RelativePath + " (" + root.Keys.Count + " keys) - comparing CharacterModelLibrary against the shipped manifest";
            }
            catch (Exception ex)
            {
                _root = null;
                Loaded = false;
                StatusLine = "  [models] could not read " + found + " (" + ex.Message + ") - manifest checks use hardcoded goldens only";
            }
            Console.WriteLine(StatusLine);
        }

        private static string FindFile()
        {
            string[] starts = { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };
            for (int s = 0; s < starts.Length; s++)
            {
                if (string.IsNullOrEmpty(starts[s])) continue;
                DirectoryInfo dir;
                try
                {
                    dir = new DirectoryInfo(starts[s]);
                }
                catch (Exception)
                {
                    continue;
                }
                for (int depth = 0; depth < 12 && dir != null; depth++)
                {
                    string direct = Path.Combine(dir.FullName, RelativePath.Replace('/', Path.DirectorySeparatorChar));
                    if (File.Exists(direct)) return direct;
                    string underGame = Path.Combine(dir.FullName, "game", RelativePath.Replace('/', Path.DirectorySeparatorChar));
                    if (File.Exists(underGame)) return underGame;
                    dir = dir.Parent;
                }
            }
            return null;
        }
    }
}
