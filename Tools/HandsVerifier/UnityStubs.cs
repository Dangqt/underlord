// HAND-WRITTEN STUBS — HARNESS ONLY (HandsVerifier). NOT Unity: models only the UnityEngine /
// UnityEngine.UI surface touched by WorldTicker, WorldCycleHud, HudFormat, ShopCounterInteractable,
// the Hands interactables and the label presets. Real Unity behaviour (Prefab wiring, Update
// timing, uGUI rendering, layout) is UNVERIFIED by this harness.
using System;
using System.Collections.Generic;

namespace UnityEngine
{
    public enum FindObjectsInactive
    {
        Exclude = 0,
        Include = 1
    }

    [AttributeUsage(AttributeTargets.Field)]
    public sealed class SerializeField : Attribute
    {
    }

    [AttributeUsage(AttributeTargets.Field)]
    public sealed class HeaderAttribute : Attribute
    {
        public HeaderAttribute(string header)
        {
        }
    }

    [AttributeUsage(AttributeTargets.Field)]
    public sealed class TooltipAttribute : Attribute
    {
        public TooltipAttribute(string tooltip)
        {
        }
    }

    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
    public sealed class RequireComponent : Attribute
    {
        public RequireComponent(Type requiredComponent)
        {
            Required = requiredComponent;
        }

        public Type Required { get; private set; }
    }

    [AttributeUsage(AttributeTargets.Class)]
    public sealed class DisallowMultipleComponent : Attribute
    {
    }

    public struct Vector3
    {
        public float x, y, z;

        public Vector3(float x, float y, float z)
        {
            this.x = x;
            this.y = y;
            this.z = z;
        }

        public static readonly Vector3 zero = new Vector3(0f, 0f, 0f);
        public static readonly Vector3 one = new Vector3(1f, 1f, 1f);
        public static readonly Vector3 up = new Vector3(0f, 1f, 0f);
        public static readonly Vector3 right = new Vector3(1f, 0f, 0f);

        public static Vector3 operator +(Vector3 a, Vector3 b) { return new Vector3(a.x + b.x, a.y + b.y, a.z + b.z); }
        public static Vector3 operator -(Vector3 a, Vector3 b) { return new Vector3(a.x - b.x, a.y - b.y, a.z - b.z); }
        public static Vector3 operator *(Vector3 a, float s) { return new Vector3(a.x * s, a.y * s, a.z * s); }
        public static Vector3 operator *(float s, Vector3 a) { return new Vector3(a.x * s, a.y * s, a.z * s); }
    }

    public struct Quaternion
    {
        public float x, y, z, w;
        public Vector3 euler;
        public static readonly Quaternion identity = new Quaternion { x = 0f, y = 0f, z = 0f, w = 1f };

        /// <summary>HARNESS STUB: records the euler angles only (no real rotation math).</summary>
        public static Quaternion Euler(float x, float y, float z)
        {
            return new Quaternion { x = 0f, y = 0f, z = 0f, w = 1f, euler = new Vector3(x, y, z) };
        }
    }

    public enum PrimitiveType
    {
        Sphere = 0,
        Capsule = 1,
        Cylinder = 2,
        Cube = 3,
        Plane = 4,
        Quad = 5
    }

    public enum RuntimeInitializeLoadType
    {
        AfterSceneLoad = 0,
        BeforeSceneLoad = 1,
        AfterAssembliesLoaded = 2,
        BeforeSplashScreen = 3,
        SubsystemRegistration = 4
    }

    [AttributeUsage(AttributeTargets.Method)]
    public sealed class RuntimeInitializeOnLoadMethodAttribute : Attribute
    {
        public RuntimeInitializeLoadType LoadType { get; private set; }

        public RuntimeInitializeOnLoadMethodAttribute()
        {
            LoadType = RuntimeInitializeLoadType.AfterSceneLoad;
        }

        public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType loadType)
        {
            LoadType = loadType;
        }
    }

    /// <summary>HARNESS STUB of Application (VfxSpawner): isPlaying defaults false (Edit Mode); VFX tests set it true in try/finally.</summary>
    public static class Application
    {
        public static bool isPlaying = false;
    }

    public class Object
    {
        public string name = "";
        /// <summary>Scene registry: everything Register()'d is returned by FindObjectsByType / FindAnyObjectByType.</summary>
        public static readonly List<Object> SceneObjects = new List<Object>();
        /// <summary>Stub of Object.Destroy(obj, delay): every call is recorded as (object, delay) in order.</summary>
        public static readonly List<KeyValuePair<Object, float>> DestroyCalls = new List<KeyValuePair<Object, float>>();
        /// <summary>Stub of Object.Instantiate: every returned top-level clone, in order.</summary>
        public static readonly List<GameObject> Instantiated = new List<GameObject>();

        public static void Register(Object o)
        {
            if (o != null && !SceneObjects.Contains(o)) SceneObjects.Add(o);
        }

        public static T[] FindObjectsByType<T>(FindObjectsInactive inactive) where T : Object
        {
            List<T> found = new List<T>();
            for (int i = 0; i < SceneObjects.Count; i++)
            {
                T match = SceneObjects[i] as T;
                if (match != null) found.Add(match);
            }
            return found.ToArray();
        }

        public static T FindAnyObjectByType<T>(FindObjectsInactive inactive) where T : Object
        {
            for (int i = 0; i < SceneObjects.Count; i++)
            {
                T match = SceneObjects[i] as T;
                if (match != null) return match;
            }
            return null;
        }

        /// <summary>Non-generic overload (UnityEngine.Object.FindAnyObjectByType(Type, FindObjectsInactive)): ShopCounterInteractable's duck-typed VendorScreenUI lookup.</summary>
        public static Object FindAnyObjectByType(Type type, FindObjectsInactive inactive)
        {
            if (type == null) return null;
            for (int i = 0; i < SceneObjects.Count; i++)
            {
                if (SceneObjects[i] != null && type.IsInstanceOfType(SceneObjects[i])) return SceneObjects[i];
            }
            return null;
        }

        public static void Destroy(Object obj)
        {
            Destroy(obj, 0f);
        }

        public static void Destroy(Object obj, float t)
        {
            if (obj == null) return;
            DestroyCalls.Add(new KeyValuePair<Object, float>(obj, t));
        }

        public static void DontDestroyOnLoad(Object target)
        {
        }

        public static GameObject Instantiate(GameObject original)
        {
            return Clone(original, null, true);
        }

        public static GameObject Instantiate(GameObject original, Transform parent, bool instantiateInWorldSpace)
        {
            return Clone(original, parent, true);
        }

        private static GameObject Clone(GameObject original, Transform parent, bool record)
        {
            if (original == null) return null;
            GameObject copy = new GameObject(original.name);
            if (original.transform != null)
            {
                copy.transform.position = original.transform.position;
                copy.transform.localPosition = original.transform.localPosition;
                copy.transform.localRotation = original.transform.localRotation;
                copy.transform.localScale = original.transform.localScale;
                for (int i = 0; i < original.transform.childCount; i++)
                {
                    Transform child = original.transform.GetChild(i);
                    GameObject childCopy = child != null ? Clone(child.gameObject, null, false) : null;
                    if (childCopy != null) childCopy.transform.SetParent(copy.transform, false);
                }
            }
            for (int i = 0; i < original.components.Count; i++)
            {
                Component c = original.components[i];
                ParticleSystem src = c as ParticleSystem;
                if (src != null)
                {
                    ParticleSystem ps = copy.AddComponent<ParticleSystem>();
                    ps.main = src.main;
                }
            }
            if (parent != null) copy.transform.SetParent(parent, false);
            if (record) Instantiated.Add(copy);
            return copy;
        }
    }

    public class GameObject : Object
    {
        public bool activeSelf = true;
        public Transform transform;
        internal readonly List<Component> components = new List<Component>();

        public GameObject(string name = "")
        {
            this.name = name ?? "";
            transform = new Transform();
            transform.owner = this;
            transform.name = this.name;
        }

        public void SetActive(bool value)
        {
            activeSelf = value;
        }

        public T AddComponent<T>() where T : Component, new()
        {
            T c = new T();
            c.owner = this;
            c.name = this.name;
            components.Add(c);
            return c;
        }

        public T GetComponent<T>() where T : Component
        {
            for (int i = 0; i < components.Count; i++)
            {
                T m = components[i] as T;
                if (m != null) return m;
            }
            return null;
        }

        public T[] GetComponentsInChildren<T>(bool includeInactive) where T : Component
        {
            List<T> found = new List<T>();
            CollectInChildren(transform, found, includeInactive);
            return found.ToArray();
        }

        public T[] GetComponentsInChildren<T>() where T : Component
        {
            return GetComponentsInChildren<T>(false);
        }

        private static void CollectInChildren<T>(Transform t, List<T> found, bool includeInactive) where T : Component
        {
            if (t == null) return;
            GameObject go = t.gameObject;
            if (go == null) return;
            if (!includeInactive && !go.activeSelf) return;
            for (int i = 0; i < go.components.Count; i++)
            {
                T m = go.components[i] as T;
                if (m != null) found.Add(m);
            }
            for (int i = 0; i < t.childCount; i++) CollectInChildren(t.GetChild(i), found, includeInactive);
        }

        /// <summary>HARNESS STUB of GameObject.CreatePrimitive: a new object with a Renderer (no mesh, no collider).</summary>
        public static GameObject CreatePrimitive(PrimitiveType type)
        {
            GameObject go = new GameObject(type.ToString() + "_Stub");
            go.AddComponent<Renderer>();
            return go;
        }

        /// <summary>Stub of GameObject.Find: first registered scene object with that exact name.</summary>
        public static GameObject Find(string name)
        {
            for (int i = 0; i < SceneObjects.Count; i++)
            {
                GameObject go = SceneObjects[i] as GameObject;
                if (go != null && go.name == name) return go;
            }
            return null;
        }
    }

    public class Transform : Component
    {
        public Vector3 position;
        public Vector3 localPosition;
        public Quaternion rotation = Quaternion.identity;
        public Quaternion localRotation = Quaternion.identity;
        public Vector3 localScale = Vector3.one;
        public Vector3 eulerAngles = Vector3.zero;

        private Transform _parent;
        private readonly List<Transform> _children = new List<Transform>();

        public Transform parent { get { return _parent; } }
        public int childCount { get { return _children.Count; } }
        public Transform GetChild(int index) { return _children[index]; }

        public void SetParent(Transform p, bool worldPositionStays)
        {
            if (_parent != null) _parent._children.Remove(this);
            _parent = p;
            if (p != null && !p._children.Contains(this)) p._children.Add(this);
        }

        public void SetParent(Transform p)
        {
            SetParent(p, true);
        }

        public Transform Find(string childName)
        {
            for (int i = 0; i < _children.Count; i++)
            {
                Transform c = _children[i];
                if (c != null && c.gameObject != null && c.gameObject.name == childName) return c;
            }
            return null;
        }
    }

    public class Component : Object
    {
        internal GameObject owner;

        public GameObject gameObject { get { return owner; } }
        public Transform transform { get { return owner != null ? owner.transform : null; } }

        public T GetComponent<T>() where T : Component
        {
            return owner != null ? owner.GetComponent<T>() : null;
        }

        public T GetComponentInChildren<T>(bool includeInactive) where T : Component
        {
            if (owner == null) return null;
            T[] found = owner.GetComponentsInChildren<T>(includeInactive);
            return found != null && found.Length > 0 ? found[0] : null;
        }

        public T[] GetComponentsInChildren<T>(bool includeInactive) where T : Component
        {
            if (owner == null) return new T[0];
            return owner.GetComponentsInChildren<T>(includeInactive);
        }
    }

    public class Behaviour : Component
    {
        public bool enabled = true;
        public bool isActiveAndEnabled { get { return enabled && owner != null && owner.activeSelf; } }
    }

    public class MonoBehaviour : Behaviour
    {
    }

    /// <summary>HARNESS STUB of Camera: only Camera.main (TributeDirector player probe) is modelled.</summary>
    public class Camera : Behaviour
    {
        public static Camera main;
    }

    public class Collider : Component
    {
        public bool enabled = true;
    }

    /// <summary>HARNESS STUB of Shader: Find records every requested name and returns a stub (or null when ReturnNull is set).</summary>
    public class Shader : Object
    {
        public static readonly List<string> FindCalls = new List<string>();
        public static bool ReturnNull;
        public static bool ThrowOnFind;

        public static Shader Find(string name)
        {
            FindCalls.Add(name ?? "");
            if (ThrowOnFind) throw new Exception("Shader.Find simulated failure: " + name);
            if (ReturnNull) return null;
            return new Shader { name = name ?? "" };
        }

        public static void Clear()
        {
            FindCalls.Clear();
            ReturnNull = false;
            ThrowOnFind = false;
        }
    }

    /// <summary>HARNESS STUB of Vector2.</summary>
    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
    }

    /// <summary>HARNESS STUB of Texture2D.</summary>
    public class Texture2D : Object
    {
    }

    /// <summary>HARNESS STUB of MaterialPropertyBlock.</summary>
    public class MaterialPropertyBlock
    {
        public readonly Dictionary<string, Color> Colors = new Dictionary<string, Color>();
        public void SetColor(string name, Color value) { Colors[name] = value; }
    }

    /// <summary>HARNESS STUB of Material: a runtime material with a property dictionary (HasProperty / SetColor / GetColor).</summary>
    public class Material : Object
    {
        public readonly Dictionary<string, Color> Colors = new Dictionary<string, Color>();
        public readonly Dictionary<string, float> Floats = new Dictionary<string, float>();
        public readonly Dictionary<string, Object> Textures = new Dictionary<string, Object>();
        public Shader shader;

        public Material(Shader shader)
        {
            this.shader = shader;
        }

        public bool HasProperty(string name)
        {
            return name == "_BaseColor" || name == "_Color" || name == "_EmissionColor"
                || name == "_Metallic" || name == "_Smoothness" || name == "_BaseMap"
                || name == "_MainTex" || name == "_BumpMap" || name == "_BumpScale";
        }

        public void SetColor(string name, Color value) { Colors[name] = value; }
        public void SetFloat(string name, float value) { Floats[name] = value; }
        public void SetTexture(string name, Object value) { Textures[name] = value; }
        public void SetTextureScale(string name, Vector2 scale) { }
        public void EnableKeyword(string keyword) { }

        public Color GetColor(string name)
        {
            Color c;
            return Colors.TryGetValue(name, out c) ? c : new Color(0f, 0f, 0f, 0f);
        }
    }

    /// <summary>HARNESS STUB of Renderer (lit by AmbientTownAtmosphere silhouette tests).</summary>
    public class Renderer : Component
    {
        public Material sharedMaterial;
        public Material material;
        private MaterialPropertyBlock _block;
        public void GetPropertyBlock(MaterialPropertyBlock block) { }
        public void SetPropertyBlock(MaterialPropertyBlock block) { _block = block; }
    }

    public class MeshRenderer : Renderer
    {
    }

    /// <summary>HARNESS STUB of Light: only presence checks (AmbientTownAtmosphere must never add one; lamp lookup uses GetComponent&lt;Light&gt;).</summary>
    public class Light : Behaviour
    {
    }

    public class BoxCollider : Collider
    {
    }

    public enum ParticleSystemStopBehavior
    {
        StopEmittingAndClear = 0,
        StopEmitting = 1
    }

    /// <summary>HARNESS STUB of ParticleSystem: main.duration / main.startLifetime.constantMax reads, Play/Stop counting.</summary>
    public class ParticleSystem : Component
    {
        public MainModule main = new MainModule();
        public int playCalls;
        public int stopCalls;
        public bool playing;

        public void Play() { playCalls++; playing = true; }
        public void Play(bool withChildren) { playCalls++; playing = true; }
        public void Stop() { stopCalls++; playing = false; }
        public void Stop(bool withChildren) { stopCalls++; playing = false; }
        public void Stop(bool withChildren, ParticleSystemStopBehavior stopBehavior) { stopCalls++; playing = false; }

        public struct MainModule
        {
            public float duration;
            public MinMaxCurve startLifetime;
        }

        public struct MinMaxCurve
        {
            public float constant;
            public float constantMin;
            public float constantMax;

            public MinMaxCurve(float value)
            {
                constant = value;
                constantMin = value;
                constantMax = value;
            }
        }
    }

    /// <summary>HARNESS STUB of Resources: path -> object store + Load call counter (VfxSpawner "VFX/&lt;name&gt;").</summary>
    public static class Resources
    {
        public static readonly Dictionary<string, Object> Store = new Dictionary<string, Object>();
        public static readonly List<string> LoadCalls = new List<string>();
        public static int LoadsAttempted;
        public static bool ThrowOnLoad;

        public static T Load<T>(string path) where T : Object
        {
            LoadsAttempted++;
            LoadCalls.Add(path);
            if (ThrowOnLoad) throw new Exception("Resources.Load simulated failure: " + path);
            Object found;
            if (path != null && Store.TryGetValue(path, out found)) return found as T;
            return null;
        }

        public static void Clear()
        {
            Store.Clear();
            LoadCalls.Clear();
            LoadsAttempted = 0;
            ThrowOnLoad = false;
        }
    }

    public struct Color
    {
        public float r, g, b, a;

        public Color(float r, float g, float b, float a = 1f)
        {
            this.r = r;
            this.g = g;
            this.b = b;
            this.a = a;
        }

        public static Color white { get { return new Color(1f, 1f, 1f, 1f); } }
        public static Color black { get { return new Color(0f, 0f, 0f, 1f); } }
        public override string ToString() { return "RGBA(" + r + "," + g + "," + b + "," + a + ")"; }
    }

    public static class Mathf
    {
        public static float Clamp01(float v)
        {
            if (v < 0f) return 0f;
            if (v > 1f) return 1f;
            return v;
        }

        public static int CeilToInt(float v)
        {
            return (int)Math.Ceiling(v);
        }
    }

    public static class Time
    {
        public static float deltaTime = 0f;
        public static float time = 0f;
        public static int frameCount = 0;
    }

    public static class Debug
    {
        public static readonly List<string> Warnings = new List<string>();
        public static readonly List<string> Errors = new List<string>();

        public static void LogWarning(object message)
        {
            Warnings.Add(message != null ? message.ToString() : "");
        }

        public static void LogError(object message)
        {
            Errors.Add(message != null ? message.ToString() : "");
        }

        public static void LogException(Exception exception)
        {
            Errors.Add(exception != null ? exception.Message : "");
        }

        public static void Clear()
        {
            Warnings.Clear();
            Errors.Clear();
        }
    }
}

namespace UnityEngine.UI
{
    public class Graphic : UnityEngine.MonoBehaviour
    {
        public UnityEngine.Color color = UnityEngine.Color.white;
    }

    public class Text : Graphic
    {
        public string text = "";
    }

    public class Image : Graphic
    {
        public float fillAmount = 1f;
    }
}

namespace Underlord.Gameplay
{
    /// <summary>
    /// HARNESS STUB of GrandTownBuilder: AmbientTownAtmosphere only reads the static Instance (null in the
    /// harness, so the legacy silhouettes still build and the dusk/tick tests stay meaningful).
    /// </summary>
    public class GrandTownBuilder : UnityEngine.MonoBehaviour
    {
        public static GrandTownBuilder Instance;
    }

    /// <summary>HARNESS STUB of DayNightLightingRig (real: Scripts/Gameplay/Presentation/DayNightLightingRig.cs, needs URP/rendering). Only TimeOfDay01 is read by AmbientTownAtmosphere.</summary>
    public class DayNightLightingRig : UnityEngine.MonoBehaviour
    {
        public float TimeOfDay01 = 0.30f;
    }

    // MinigameDirector is NOT stubbed any more: the real Scripts/Gameplay/Minigames/MinigameDirector.cs
    // is compiled (BEE Core minigame engines come from Core/Sim/Minigames/*).

    /// <summary>HARNESS STUB of DialogueRunner (real: Scripts/Gameplay/Dialogue/DialogueRunner.cs): the ticker / HUD only read IsOpen + isActiveAndEnabled.</summary>
    public class DialogueRunner : UnityEngine.MonoBehaviour
    {
        public bool IsOpen;
    }
}

namespace Underlord.UI
{
    using Underlord.Gameplay;

    /// <summary>HARNESS STUB of WorldReportUI (real: Scripts/UI/WorldReportUI.cs): IWorldReportView + IsVisible for the HUD.</summary>
    public class WorldReportUI : UnityEngine.MonoBehaviour, IWorldReportView
    {
        public bool IsVisible { get; set; }
        public readonly List<WorldCycleReport> Shown = new List<WorldCycleReport>();

        public void Show(WorldCycleReport report)
        {
            IsVisible = true;
            Shown.Add(report);
        }
    }

    /// <summary>HARNESS STUB of AwayDigestUI (real: Scripts/UI/AwayDigestUI.cs): only IsShowing is read.</summary>
    public class AwayDigestUI : UnityEngine.MonoBehaviour
    {
        public bool IsShowing { get; set; }
    }
}
