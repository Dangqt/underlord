// Hand-written minimal UnityEngine / UnityEditor surface so the BalanceSim tool can compile AND run
// the real CoreDataSeeder + Core/Unity adapters against an in-memory AssetDatabase (NOT real Unity).
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace UnityEngine
{
    public class Object { public string name; }
    public class ScriptableObject : Object
    {
        public static T CreateInstance<T>() where T : ScriptableObject { return Activator.CreateInstance<T>(); }
    }
    public sealed class GameObject : Object { }
    public sealed class Sprite : Object { }
    public sealed class AudioClip : Object { }
    public sealed class TextAsset : Object { public string text; }
    public struct Color { public float r, g, b, a; public Color(float r, float g, float b, float a) { this.r = r; this.g = g; this.b = b; this.a = a; } public static Color white { get { return new Color(1, 1, 1, 1); } } public static Color magenta { get { return new Color(1, 0, 1, 1); } } }
    public struct Vector2 { public float x, y; public Vector2(float x, float y) { this.x = x; this.y = y; } }
    public static class ColorUtility
    {
        public static bool TryParseHtmlString(string html, out Color color)
        {
            color = Color.white;
            if (string.IsNullOrEmpty(html)) return false;
            string s = html.TrimStart('#');
            if (s.Length != 6 && s.Length != 8) return false;
            int r = Convert.ToInt32(s.Substring(0, 2), 16);
            int g = Convert.ToInt32(s.Substring(2, 2), 16);
            int b = Convert.ToInt32(s.Substring(4, 2), 16);
            int a = s.Length == 8 ? Convert.ToInt32(s.Substring(6, 2), 16) : 255;
            color = new Color(r / 255f, g / 255f, b / 255f, a / 255f);
            return true;
        }
    }
    public static class Debug
    {
        public static readonly List<string> Logs = new List<string>();
        public static readonly List<string> Warnings = new List<string>();
        public static readonly List<string> Errors = new List<string>();
        public static void Log(object m) { Logs.Add(m == null ? "" : m.ToString()); }
        public static void LogWarning(object m) { Warnings.Add(m == null ? "" : m.ToString()); }
        public static void LogError(object m) { Errors.Add(m == null ? "" : m.ToString()); }
    }
    public static class JsonUtility
    {
        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions { IncludeFields = true };
        public static string ToJson(object o, bool pretty = false) { return JsonSerializer.Serialize(o, o.GetType(), Options); }
        public static T FromJson<T>(string json) { return JsonSerializer.Deserialize<T>(json, Options); }
    }
    public static class Application { public static string persistentDataPath { get { return System.IO.Path.Combine(System.IO.Path.GetTempPath(), "underlord-balancesim"); } } }
    public sealed class SerializeField : Attribute { }
    public sealed class CreateAssetMenuAttribute : Attribute { public string fileName; public string menuName; public int order; }
    public enum RuntimeInitializeLoadType { AfterSceneLoad, BeforeSceneLoad, AfterAssembliesLoaded, BeforeSplashScreen, SubsystemRegistration }
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class RuntimeInitializeOnLoadMethodAttribute : Attribute { public RuntimeInitializeOnLoadMethodAttribute() { } public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType t) { } }
    public class Component : Object { }
    public class Behaviour : Component { public bool enabled; }
    public class MonoBehaviour : Behaviour { }
    public static class Time { public static float unscaledDeltaTime { get { return 0f; } } }
}

namespace UnityEditor
{
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class MenuItemAttribute : Attribute
    {
        public MenuItemAttribute(string itemName) { }
        public MenuItemAttribute(string itemName, bool isValidateFunction) { }
        public MenuItemAttribute(string itemName, bool isValidateFunction, int priority) { }
    }

    public static class EditorUtility
    {
        public static readonly List<string> Dirty = new List<string>();
        public static void SetDirty(UnityEngine.Object o) { Dirty.Add(o == null ? "<null>" : o.name); }
    }

    /// <summary>In-memory AssetDatabase: one dictionary path -> asset object, folder set, create counter.</summary>
    public static class AssetDatabase
    {
        public static readonly Dictionary<string, UnityEngine.Object> Assets = new Dictionary<string, UnityEngine.Object>();
        public static readonly HashSet<string> Folders = new HashSet<string> { "Assets" };
        public static int CreateAssetCalls;
        public static int SaveAssetsCalls;
        public static int RefreshCalls;

        public static T LoadAssetAtPath<T>(string path) where T : UnityEngine.Object
        {
            UnityEngine.Object o;
            if (!Assets.TryGetValue(path, out o)) return null;
            return o as T;
        }

        public static void CreateAsset(UnityEngine.Object asset, string path)
        {
            CreateAssetCalls++;
            if (Assets.ContainsKey(path)) throw new InvalidOperationException("CreateAsset on existing path " + path);
            string folder = path.Substring(0, path.LastIndexOf('/'));
            if (!Folders.Contains(folder)) throw new InvalidOperationException("CreateAsset into missing folder " + folder);
            asset.name = path.Substring(path.LastIndexOf('/') + 1);
            Assets[path] = asset;
        }

        public static bool IsValidFolder(string folder) { return Folders.Contains(folder); }

        public static string CreateFolder(string parent, string newFolderName)
        {
            string next = parent + "/" + newFolderName;
            Folders.Add(next);
            return next;
        }

        public static void SaveAssets() { SaveAssetsCalls++; }
        public static void Refresh() { RefreshCalls++; }

        public static void SeedTextAsset(string path, string text)
        {
            Assets[path] = new UnityEngine.TextAsset { name = path.Substring(path.LastIndexOf('/') + 1), text = text };
            string folder = path.Substring(0, path.LastIndexOf('/'));
            while (!string.IsNullOrEmpty(folder) && folder.Contains("/"))
            {
                Folders.Add(folder);
                folder = folder.Substring(0, folder.LastIndexOf('/'));
            }
        }
    }
}
