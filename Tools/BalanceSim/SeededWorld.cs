using System;
using System.Collections.Generic;
using System.IO;
using Underlord.Core;
using Underlord.Core.UnityEditorTools;
using UnityEditor;

namespace BalanceSim
{
    /// <summary>
    /// Builds the REAL seeded catalog + BalanceConfig by running the real CoreDataSeeder.Seed()
    /// against an in-memory AssetDatabase stub (the same approach as the seedcheck harness):
    /// dialogue JSON files from Assets/_Project/Data/Dialogue are registered as TextAssets, the
    /// seeder creates every ScriptableObject asset (BalanceConfig, products, ingredients, effects,
    /// businesses, sites, cities, factions, underlinks, traits, routes, mutation rules, crises,
    /// storylets, nemeses, GameDatabase), then GameDatabaseAsset.BuildCatalog() /
    /// BuildBalanceConfig() produce the engine-free data the simulator reads.
    /// </summary>
    internal static class SeededWorld
    {
        public static string FindGameRoot()
        {
            string[] roots = { AppContext.BaseDirectory, Directory.GetCurrentDirectory() };
            for (int r = 0; r < roots.Length; r++)
            {
                string dir = roots[r];
                for (int depth = 0; depth < 14 && !string.IsNullOrEmpty(dir); depth++)
                {
                    string candidate = Path.Combine(dir, "Assets", "_Project", "Data", "Dialogue");
                    if (Directory.Exists(candidate)) return dir;
                    candidate = Path.Combine(dir, "game", "Assets", "_Project", "Data", "Dialogue");
                    if (Directory.Exists(candidate)) return Path.Combine(dir, "game");
                    DirectoryInfo parent = Directory.GetParent(dir);
                    if (parent == null) break;
                    dir = parent.FullName;
                }
            }
            return null;
        }

        /// <summary>Seeds the real content and returns the catalog + config. Throws when the content is missing or the seeder reports errors.</summary>
        public static WorldCatalog Build(out BalanceConfig config)
        {
            string gameRoot = FindGameRoot();
            if (gameRoot == null) throw new InvalidOperationException("could not locate game/Assets/_Project/Data/Dialogue from " + AppContext.BaseDirectory);
            string dialogueDir = Path.Combine(gameRoot, "Assets", "_Project", "Data", "Dialogue");
            string[] files = Directory.GetFiles(dialogueDir, "*.json");
            Array.Sort(files, StringComparer.Ordinal);
            for (int i = 0; i < files.Length; i++)
            {
                string name = Path.GetFileName(files[i]);
                AssetDatabase.SeedTextAsset(CoreDataSeeder.DialogueFolder + "/" + name, File.ReadAllText(files[i]));
            }

            UnityEngine.Debug.Logs.Clear();
            UnityEngine.Debug.Warnings.Clear();
            UnityEngine.Debug.Errors.Clear();
            CoreDataSeeder.Seed();
            for (int i = 0; i < UnityEngine.Debug.Errors.Count; i++)
            {
                Console.WriteLine("[seeder error] " + UnityEngine.Debug.Errors[i]);
            }
            if (UnityEngine.Debug.Errors.Count > 0) throw new InvalidOperationException("CoreDataSeeder reported " + UnityEngine.Debug.Errors.Count + " error(s)");
            for (int i = 0; i < UnityEngine.Debug.Warnings.Count; i++)
            {
                Console.WriteLine("[seeder warning] " + UnityEngine.Debug.Warnings[i]);
            }

            GameDatabaseAsset db = AssetDatabase.LoadAssetAtPath<GameDatabaseAsset>(CoreDataSeeder.DatabasePath);
            if (db == null) throw new InvalidOperationException("GameDatabase.asset was not created at " + CoreDataSeeder.DatabasePath);
            config = db.BuildBalanceConfig();
            WorldCatalog catalog = db.BuildCatalog();
            return catalog;
        }
    }
}
