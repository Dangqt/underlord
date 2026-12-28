using System.IO;
using UnityEngine;

namespace Underlord.Core
{
    /// <summary>
    /// Production save storage: one JSON file per slot under Application.persistentDataPath
    /// (default: persistentDataPath/save.json). UNVERIFIED against the Unity Editor on this machine.
    /// </summary>
    public sealed class FileSaveStore : ISaveStore
    {
        private readonly string _rootDirectory;

        public FileSaveStore(string rootDirectory = null)
        {
            _rootDirectory = string.IsNullOrEmpty(rootDirectory) ? Application.persistentDataPath : rootDirectory;
        }

        public string RootDirectory { get { return _rootDirectory; } }

        public string PathFor(string slot)
        {
            return Path.Combine(_rootDirectory, SanitiseSlot(slot) + ".json");
        }

        public bool Exists(string slot)
        {
            return File.Exists(PathFor(slot));
        }

        public string Read(string slot)
        {
            return File.ReadAllText(PathFor(slot));
        }

        public void Write(string slot, string content)
        {
            if (!Directory.Exists(_rootDirectory)) Directory.CreateDirectory(_rootDirectory);
            File.WriteAllText(PathFor(slot), content);
        }

        public void Delete(string slot)
        {
            string path = PathFor(slot);
            if (File.Exists(path)) File.Delete(path);
        }

        private static string SanitiseSlot(string slot)
        {
            if (string.IsNullOrEmpty(slot)) return Underlord.Core.SaveSystem.DefaultSlot;
            char[] invalid = Path.GetInvalidFileNameChars();
            char[] chars = slot.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                for (int j = 0; j < invalid.Length; j++)
                {
                    if (chars[i] == invalid[j]) chars[i] = '_';
                }
            }
            return new string(chars);
        }
    }
}
