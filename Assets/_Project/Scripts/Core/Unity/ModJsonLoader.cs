using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Underlord.Core
{
    /// <summary>
    /// L10 Unity-side mod loader. Reads every *.json in a mods directory (sorted ordinally for a
    /// deterministic order), parses each file with JsonUtility.FromJson&lt;ModPack&gt;, applies
    /// the packs through the engine-free ModApplier.Apply(baseCatalog, packs) and logs
    /// "[Mods] loaded N pack(s)" (via the supplied log callback, else Debug.Log). A file that
    /// fails to parse is skipped with a "[Mods] failed to read ..." line and does not stop the
    /// others. Never mutates baseCatalog. Compile-safe without Unity Editor.
    /// </summary>
    public static class ModJsonLoader
    {
        /// <summary>Loads modsDirectory/*.json (if the directory exists) and returns ModApplier.Apply(baseCatalog, packs).</summary>
        public static WorldCatalog LoadAndApply(WorldCatalog baseCatalog, string modsDirectory, Action<string> log = null)
        {
            List<ModPack> packs = LoadPacks(modsDirectory, log);
            return ModApplier.Apply(baseCatalog ?? new WorldCatalog(), packs);
        }

        /// <summary>Parses modsDirectory/*.json into ModPacks (missing directory -> empty list).</summary>
        public static List<ModPack> LoadPacks(string modsDirectory, Action<string> log = null)
        {
            List<ModPack> packs = new List<ModPack>();
            if (string.IsNullOrEmpty(modsDirectory) || !Directory.Exists(modsDirectory))
            {
                Log(log, "[Mods] loaded 0 pack(s)");
                return packs;
            }
            string[] files = Directory.GetFiles(modsDirectory, "*.json");
            Array.Sort(files, StringComparer.Ordinal);
            for (int i = 0; i < files.Length; i++)
            {
                string file = files[i];
                try
                {
                    string text = File.ReadAllText(file);
                    ModPack pack = JsonUtility.FromJson<ModPack>(text);
                    if (pack == null)
                    {
                        Log(log, "[Mods] failed to read " + Path.GetFileName(file) + ": parsed to null");
                        continue;
                    }
                    packs.Add(pack);
                }
                catch (Exception ex)
                {
                    Log(log, "[Mods] failed to read " + Path.GetFileName(file) + ": " + ex.Message);
                }
            }
            Log(log, "[Mods] loaded " + packs.Count.ToString(System.Globalization.CultureInfo.InvariantCulture) + " pack(s)");
            return packs;
        }

        private static void Log(Action<string> log, string message)
        {
            if (log != null) log(message);
            else Debug.Log(message);
        }
    }
}
