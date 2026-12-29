// HAND-WRITTEN STUBS — HARNESS ONLY. These are NOT Unity: they exist so CharacterVerifier can
// compile and smoke-run the thin Unity layer of Scripts/Gameplay/Characters on a machine without
// the Unity Editor. They model only the API surface that layer touches (Vector3, Color, Quaternion,
// GameObject, Transform, MonoBehaviour, Mesh, Material, Shader, Renderer, MeshFilter,
// CapsuleCollider, ...). Real Unity behaviour (serialization, Awake order, rendering, shaders) is
// UNVERIFIED by this harness.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using UnityEngine;

namespace UnityEngine
{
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

    [AttributeUsage(AttributeTargets.Class)]
    public sealed class DisallowMultipleComponent : Attribute
    {
    }

    [AttributeUsage(AttributeTargets.Class)]
    public sealed class AddComponentMenu : Attribute
    {
        public AddComponentMenu(string menuName)
        {
        }

        public AddComponentMenu(string menuName, int order)
        {
        }
    }

    public struct Vector2
    {
        public float x;
        public float y;

        public Vector2(float x, float y)
        {
            this.x = x;
            this.y = y;
        }
    }

    public struct Vector3
    {
        public float x;
        public float y;
        public float z;

        public Vector3(float x, float y, float z)
        {
            this.x = x;
            this.y = y;
            this.z = z;
        }

        public static Vector3 zero { get { return new Vector3(0f, 0f, 0f); } }
        public static Vector3 one { get { return new Vector3(1f, 1f, 1f); } }
        public static Vector3 up { get { return new Vector3(0f, 1f, 0f); } }

        public float magnitude
        {
            get { return (float)Math.Sqrt((double)x * x + (double)y * y + (double)z * z); }
        }

        public static Vector3 operator +(Vector3 a, Vector3 b) { return new Vector3(a.x + b.x, a.y + b.y, a.z + b.z); }
        public static Vector3 operator -(Vector3 a, Vector3 b) { return new Vector3(a.x - b.x, a.y - b.y, a.z - b.z); }
        public static Vector3 operator -(Vector3 a) { return new Vector3(-a.x, -a.y, -a.z); }
        public static Vector3 operator *(Vector3 a, float s) { return new Vector3(a.x * s, a.y * s, a.z * s); }
        public static Vector3 operator *(float s, Vector3 a) { return new Vector3(a.x * s, a.y * s, a.z * s); }
        public static Vector3 operator /(Vector3 a, float s) { return new Vector3(a.x / s, a.y / s, a.z / s); }

        public static Vector3 Cross(Vector3 a, Vector3 b)
        {
            return new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
        }

        public override string ToString()
        {
            return "(" + x.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + ", " + y.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + ", " + z.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + ")";
        }
    }

    public struct Color
    {
        public float r;
        public float g;
        public float b;
        public float a;

        public Color(float r, float g, float b, float a)
        {
            this.r = r;
            this.g = g;
            this.b = b;
            this.a = a;
        }

        public Color(float r, float g, float b)
        {
            this.r = r;
            this.g = g;
            this.b = b;
            this.a = 1f;
        }

        public static Color white { get { return new Color(1f, 1f, 1f, 1f); } }
        public static Color black { get { return new Color(0f, 0f, 0f, 1f); } }

        public override string ToString()
        {
            return "RGBA(" + r.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + ", " + g.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + ", " + b.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + ", " + a.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + ")";
        }
    }

    public static class Mathf
    {
        public const float PI = 3.14159265358979f;
        public const float Deg2Rad = PI / 180f;
        public const float Rad2Deg = 180f / PI;

        public static float Abs(float f) { return Math.Abs(f); }
        public static float Sin(float f) { return (float)Math.Sin(f); }
        public static float Cos(float f) { return (float)Math.Cos(f); }
        public static float Atan2(float y, float x) { return (float)Math.Atan2(y, x); }
        public static float Asin(float f) { return (float)Math.Asin(f); }
        public static float Sqrt(float f) { return (float)Math.Sqrt(f); }
        public static float Min(float a, float b) { return a < b ? a : b; }
        public static float Max(float a, float b) { return a > b ? a : b; }
        public static float Clamp(float value, float min, float max) { return value < min ? min : (value > max ? max : value); }
        public static float Clamp01(float value) { return value < 0f ? 0f : (value > 1f ? 1f : value); }

        public static float MoveTowards(float current, float target, float maxDelta)
        {
            if (Math.Abs(target - current) <= maxDelta) return target;
            return current + Math.Sign(target - current) * maxDelta;
        }
    }

    public enum FindObjectsInactive
    {
        Exclude = 0,
        Include = 1
    }

    public enum FindObjectsSortMode
    {
        None = 0,
        InstanceID = 1
    }

    public static class Time
    {
        public static int frameCount = 0;
        public static float deltaTime = 0.016f;
        public static float time = 0f;
    }

    public struct Bounds
    {
        public Vector3 center;
        public Vector3 size;

        public Bounds(Vector3 center, Vector3 size)
        {
            this.center = center;
            this.size = size;
        }

        public Vector3 min { get { return center - size * 0.5f; } }
        public Vector3 max { get { return center + size * 0.5f; } }

        public void Encapsulate(Bounds other)
        {
            Vector3 a = min;
            Vector3 b = max;
            Vector3 c = other.min;
            Vector3 d = other.max;
            float minX = a.x < c.x ? a.x : c.x, minY = a.y < c.y ? a.y : c.y, minZ = a.z < c.z ? a.z : c.z;
            float maxX = b.x > d.x ? b.x : d.x, maxY = b.y > d.y ? b.y : d.y, maxZ = b.z > d.z ? b.z : d.z;
            center = new Vector3((minX + maxX) * 0.5f, (minY + maxY) * 0.5f, (minZ + maxZ) * 0.5f);
            size = new Vector3(maxX - minX, maxY - minY, maxZ - minZ);
        }
    }

    public struct Quaternion
    {
        public float x;
        public float y;
        public float z;
        public float w;

        public Quaternion(float x, float y, float z, float w)
        {
            this.x = x;
            this.y = y;
            this.z = z;
            this.w = w;
        }

        public static Quaternion identity { get { return new Quaternion(0f, 0f, 0f, 1f); } }

        /// <summary>STUB: ZXY Euler angles in degrees as recorded by the last Euler() / operator* (transform.eulerAngles feeds from the Transform).</summary>
        public Vector3 eulerAngles { get { return new Vector3(eulerX, eulerY, eulerZ); } }

        /// <summary>Unity order: rotate z degrees about Z, x about X, y about Y  =>  q = qy * qx * qz.</summary>
        public static Quaternion Euler(float xDeg, float yDeg, float zDeg)
        {
            Quaternion qx = AxisAngle(1f, 0f, 0f, xDeg * Mathf.Deg2Rad);
            Quaternion qy = AxisAngle(0f, 1f, 0f, yDeg * Mathf.Deg2Rad);
            Quaternion qz = AxisAngle(0f, 0f, 1f, zDeg * Mathf.Deg2Rad);
            return qy * qx * qz;
        }

        private static Quaternion AxisAngle(float ax, float ay, float az, float radians)
        {
            float half = radians * 0.5f;
            float sin = (float)Math.Sin(half);
            return new Quaternion(ax * sin, ay * sin, az * sin, (float)Math.Cos(half));
        }

        public static Quaternion operator *(Quaternion a, Quaternion b)
        {
            return new Quaternion(
                a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y,
                a.w * b.y - a.x * b.z + a.y * b.w + a.z * b.x,
                a.w * b.z + a.x * b.y - a.y * b.x + a.z * b.w,
                a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z);
        }

        /// <summary>Angle in degrees between two rotations (Unity API).</summary>
        public static float Angle(Quaternion a, Quaternion b)
        {
            float dot = Math.Abs(a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w);
            if (dot > 1f) dot = 1f;
            return (float)(2.0 * Math.Acos(dot)) * Mathf.Rad2Deg;
        }

        // Euler angles derived from the quaternion (enough for the harness checks: pure X / pure Y / identity).
        public float eulerX
        {
            get
            {
                float v = 2f * (w * x - y * z);
                if (v > 1f) v = 1f;
                if (v < -1f) v = -1f;
                return Mathf.Asin(v) * Mathf.Rad2Deg;
            }
        }

        public float eulerY
        {
            get { return Mathf.Atan2(2f * (w * y + x * z), 1f - 2f * (y * y + x * x)) * Mathf.Rad2Deg; }
        }

        public float eulerZ
        {
            get { return Mathf.Atan2(2f * (w * z + x * y), 1f - 2f * (y * y + z * z)) * Mathf.Rad2Deg; }
        }
    }

    public static class Debug
    {
        public static readonly List<string> Logs = new List<string>();
        public static readonly List<string> Warnings = new List<string>();

        public static void Log(string message)
        {
            Logs.Add(message);
        }

        public static void LogWarning(string message)
        {
            Warnings.Add(message);
        }
    }

    public static class Application
    {
        public static bool isPlaying = false;
    }

    public static class Resources
    {
        private static readonly Dictionary<string, Object> Registry = new Dictionary<string, Object>(StringComparer.Ordinal);

        /// <summary>Harness-only: registers a fake Resources asset at "Folder/Name" (mirrors Resources.Load).</summary>
        public static void Register(string path, Object asset)
        {
            Registry[path] = asset;
        }

        public static void Clear()
        {
            Registry.Clear();
        }

        public static T Load<T>(string path) where T : Object
        {
            Object found;
            if (path != null && Registry.TryGetValue(path, out found)) return found as T;
            return null;
        }
    }

    /// <summary>HARNESS STUB of TextAsset: Resources.Load&lt;TextAsset&gt;("Characters/lieutenants") in the tests.</summary>
    public class TextAsset : Object
    {
        public string text;

        public TextAsset()
        {
        }

        public TextAsset(string text)
        {
            this.text = text;
        }
    }

    /// <summary>
    /// HARNESS STUB of JsonUtility.FromJson&lt;T&gt;(string): fills public fields (string / int / float / bool,
    /// nested [Serializable] objects and arrays of them) from MiniJson, like Unity's JsonUtility does for
    /// the simple data classes used here. Real Unity parsing is UNVERIFIED by this harness.
    /// </summary>
    public static class JsonUtility
    {
        public static T FromJson<T>(string json)
        {
            if (string.IsNullOrEmpty(json)) return default(T);
            object parsed = Underlord.CharacterVerifier.MiniJson.Parse(json);
            return (T)Fill(parsed, typeof(T));
        }

        private static object Fill(object value, Type type)
        {
            if (value == null) return type.IsValueType ? Activator.CreateInstance(type) : null;
            if (type == typeof(string)) return value as string ?? Convert.ToString(value, CultureInfo.InvariantCulture);
            if (type == typeof(int)) return (int)Math.Round((double)value);
            if (type == typeof(float)) return (float)(double)value;
            if (type == typeof(double)) return (double)value;
            if (type == typeof(bool)) return (bool)value;
            if (type.IsArray)
            {
                IList list = value as IList;
                Type elementType = type.GetElementType();
                if (list == null) return Array.CreateInstance(elementType, 0);
                Array array = Array.CreateInstance(elementType, list.Count);
                for (int i = 0; i < list.Count; i++) array.SetValue(Fill(list[i], elementType), i);
                return array;
            }
            if (type.IsClass)
            {
                Underlord.CharacterVerifier.JsonObject obj = value as Underlord.CharacterVerifier.JsonObject;
                object instance = Activator.CreateInstance(type);
                if (obj == null) return instance;
                FieldInfo[] fields = type.GetFields(BindingFlags.Public | BindingFlags.Instance);
                for (int i = 0; i < fields.Length; i++)
                {
                    if (!obj.Has(fields[i].Name)) continue;
                    fields[i].SetValue(instance, Fill(obj[fields[i].Name], fields[i].FieldType));
                }
                return instance;
            }
            return value;
        }
    }

    public class Object
    {
        public string name = string.Empty;
        internal bool destroyed;

        /// <summary>HARNESS STUB: no scene registry in the harness -> always an empty array.</summary>
        public static T[] FindObjectsByType<T>(FindObjectsInactive inactive, FindObjectsSortMode sortMode) where T : Object
        {
            return new T[0];
        }

        /// <summary>HARNESS STUB: the non-obsolete Unity 6000.7 single-argument overload (used by NpcCharacterPresenter).</summary>
        public static T[] FindObjectsByType<T>(FindObjectsInactive inactive) where T : Object
        {
            return new T[0];
        }

        /// <summary>Harness clone: copies a GameObject hierarchy (transforms + MeshRenderer/MeshFilter fields).</summary>
        public static T Instantiate<T>(T original) where T : Object
        {
            return Instantiate(original, null, false);
        }

        public static T Instantiate<T>(T original, Transform parent, bool worldPositionStays) where T : Object
        {
            if (original == null) return null;
            if (original.destroyed) throw new MissingReferenceExceptionStub();
            GameObject src = original as GameObject;
            if (src == null) return original;
            GameObject copy = CloneGameObject(src);
            if (parent != null)
            {
                copy.transform.SetParent(parent, false);
                copy.transform.localPosition = src.transform.localPosition;
                copy.transform.localRotation = src.transform.localRotation;
                copy.transform.localScale = src.transform.localScale;
            }
            return (T)(Object)copy;
        }

        public static void Destroy(Object obj)
        {
            DestroyImmediate(obj);
        }

        public static void DestroyImmediate(Object obj)
        {
            if (obj == null) return;
            GameObject go = obj as GameObject;
            if (go != null)
            {
                go.DestroyInternal();
                return;
            }
            Transform tr = obj as Transform;
            if (tr != null)
            {
                // destroying a Transform destroys its GameObject
                if (tr.owner != null) tr.owner.DestroyInternal();
                else tr.destroyed = true;
                return;
            }
            Component c = obj as Component;
            if (c != null)
            {
                c.destroyed = true;
                if (c.owner != null) c.owner.RemoveComponent(c);
                return;
            }
            obj.destroyed = true;
        }

        private static GameObject CloneGameObject(GameObject src)
        {
            GameObject copy = new GameObject(src.name);
            copy.SetActiveSilent(src.activeSelf);
            copy.transform.localPosition = src.transform.localPosition;
            copy.transform.localRotation = src.transform.localRotation;
            copy.transform.localScale = src.transform.localScale;
            List<Component> comps = src.Components;
            for (int i = 0; i < comps.Count; i++)
            {
                MeshRenderer mr = comps[i] as MeshRenderer;
                if (mr != null)
                {
                    MeshRenderer clone = copy.AddComponent<MeshRenderer>();
                    clone.sharedMaterials = mr.sharedMaterials == null ? new Material[0] : (Material[])mr.sharedMaterials.Clone();
                    clone.sharedMaterial = mr.sharedMaterial;
                    clone.enabled = mr.enabled;
                    continue;
                }
                MeshFilter mf = comps[i] as MeshFilter;
                if (mf != null)
                {
                    MeshFilter clone = copy.AddComponent<MeshFilter>();
                    clone.sharedMesh = mf.sharedMesh;
                    continue;
                }
            }
            Transform srcT = src.transform;
            for (int i = 0; i < srcT.childCount; i++)
            {
                Transform child = srcT.GetChild(i);
                GameObject childCopy = CloneGameObject(child.gameObject);
                childCopy.transform.SetParent(copy.transform, false);
                childCopy.transform.localPosition = child.localPosition;
                childCopy.transform.localRotation = child.localRotation;
                childCopy.transform.localScale = child.localScale;
            }
            return copy;
        }
    }

    /// <summary>Harness stand-in for UnityEngine.MissingReferenceException.</summary>
    public sealed class MissingReferenceExceptionStub : Exception
    {
    }

    public class Component : Object
    {
        internal GameObject owner;
        private bool _awakeCalled;

        public GameObject gameObject { get { return owner; } }
        public Transform transform { get { return owner.transform; } }

        public T GetComponent<T>() where T : Component
        {
            return owner.GetComponent<T>();
        }

        public T GetComponentInChildren<T>(bool includeInactive) where T : Component
        {
            return owner.GetComponentInChildren<T>();
        }

        /// <summary>This component's GameObject first, then each parent up the hierarchy (like Unity).</summary>
        public T GetComponentInParent<T>() where T : Component
        {
            Transform t = owner != null ? owner.transform : null;
            while (t != null)
            {
                if (t.owner != null)
                {
                    T found = t.owner.GetComponent<T>();
                    if (found != null) return found;
                }
                t = t.parent;
            }
            return null;
        }

        internal void InvokeAwakeOnce()
        {
            if (_awakeCalled || destroyed) return;
            _awakeCalled = true;
            MethodInfo awake = GetType().GetMethod("Awake", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            if (awake != null) awake.Invoke(this, null);
        }
    }

    public class Behaviour : Component
    {
        public bool enabled = true;

        public bool isActiveAndEnabled
        {
            get { return enabled && owner != null && owner.activeSelf && !destroyed; }
        }
    }

    public class MonoBehaviour : Behaviour
    {
    }

    public class Transform : Component
    {
        private readonly List<Transform> _children = new List<Transform>();
        private Vector3 _localPosition = Vector3.zero;
        private Quaternion _localRotation = Quaternion.identity;
        private Vector3 _localScale = Vector3.one;
        private Transform _parent;

        public Transform parent
        {
            get { return _parent; }
            set { SetParent(value, true); }
        }

        public int childCount { get { return _children.Count; } }

        public Vector3 localPosition
        {
            get { return _localPosition; }
            set { _localPosition = value; }
        }

        public Quaternion localRotation
        {
            get { return _localRotation; }
            set { _localRotation = value; }
        }

        public Vector3 localScale
        {
            get { return _localScale; }
            set { _localScale = value; }
        }

        // World position assumes unrotated / unscaled parents (enough for the harness checks).
        public Vector3 position
        {
            get { return _parent == null ? _localPosition : _parent.position + _localPosition; }
            set { _localPosition = _parent == null ? value : value - _parent.position; }
        }

        public Quaternion rotation
        {
            get { return _localRotation; }
            set { _localRotation = value; }
        }

        /// <summary>Local right axis (rotation * (1, 0, 0)).</summary>
        public Vector3 right { get { return Rotate(_localRotation, new Vector3(1f, 0f, 0f)); } }

        private static Vector3 Rotate(Quaternion q, Vector3 v)
        {
            // v' = v + 2*w*(q.xyz x v) + 2*(q.xyz x (q.xyz x v))
            Vector3 cross1 = new Vector3(q.y * v.z - q.z * v.y, q.z * v.x - q.x * v.z, q.x * v.y - q.y * v.x);
            Vector3 cross2 = new Vector3(q.y * cross1.z - q.z * cross1.y, q.z * cross1.x - q.x * cross1.z, q.x * cross1.y - q.y * cross1.x);
            return new Vector3(v.x + 2f * (q.w * cross1.x + cross2.x), v.y + 2f * (q.w * cross1.y + cross2.y), v.z + 2f * (q.w * cross1.z + cross2.z));
        }

        /// <summary>Euler angles (degrees) of the current rotation; setter rebuilds the rotation (Unity order ZXY via Quaternion.Euler).</summary>
        public Vector3 eulerAngles
        {
            get { return new Vector3(_localRotation.eulerX, _localRotation.eulerY, _localRotation.eulerZ); }
            set { _localRotation = Quaternion.Euler(value.x, value.y, value.z); }
        }

        public void SetParent(Transform newParent, bool worldPositionStays)
        {
            Vector3 worldPos = position;
            if (_parent != null) _parent._children.Remove(this);
            _parent = newParent;
            if (newParent != null) newParent._children.Add(this);
            if (worldPositionStays) localPosition = _parent == null ? worldPos : worldPos - _parent.position;
        }

        internal void RemoveChild(Transform child)
        {
            _children.Remove(child);
        }

        public Transform Find(string childName)
        {
            for (int i = 0; i < _children.Count; i++)
            {
                if (_children[i].gameObject.name == childName && !_children[i].destroyed) return _children[i];
            }
            return null;
        }

        public Transform GetChild(int index)
        {
            return _children[index];
        }

        internal void ClearChildren()
        {
            _children.Clear();
        }
    }

    public class GameObject : Object
    {
        private readonly List<Component> _components = new List<Component>();
        private static int _nextId = 1;

        public Transform transform { get; private set; }
        public bool activeSelf { get; private set; }
        public int layer;

        internal List<Component> Components { get { return _components; } }

        public GameObject() : this("GameObject")
        {
        }

        public GameObject(string name)
        {
            this.name = name;
            transform = new Transform();
            transform.owner = this;
            _components.Add(transform);
            activeSelf = true;
        }

        public void SetActive(bool value)
        {
            bool wasActive = activeSelf;
            activeSelf = value;
            if (value && !wasActive)
            {
                for (int i = 0; i < _components.Count; i++) ((Component)_components[i]).InvokeAwakeOnce();
            }
        }

        internal void SetActiveSilent(bool value)
        {
            activeSelf = value;
        }

        public T AddComponent<T>() where T : Component, new()
        {
            T component = new T();
            component.owner = this;
            component.name = name;
            _components.Add(component);
            if (activeSelf) component.InvokeAwakeOnce();
            return component;
        }

        internal void RemoveComponent(Component component)
        {
            _components.Remove(component);
        }

        internal void DestroyInternal()
        {
            if (destroyed) return;
            destroyed = true;
            Transform t = transform;
            if (t.parent != null) t.parent.RemoveChild(t);
            for (int i = 0; i < _components.Count; i++) _components[i].destroyed = true;
            for (int c = 0; c < t.childCount; c++) t.GetChild(c).gameObject.DestroyInternal();
            t.ClearChildren();
        }

        public T GetComponent<T>() where T : Component
        {
            for (int i = 0; i < _components.Count; i++)
            {
                T match = _components[i] as T;
                if (match != null && !_components[i].destroyed) return match;
            }
            return null;
        }

        public T GetComponentInChildren<T>(bool includeInactive) where T : Component
        {
            return GetComponentInChildren<T>();
        }

        public T GetComponentInChildren<T>() where T : Component
        {
            for (int i = 0; i < _components.Count; i++)
            {
                T match = _components[i] as T;
                if (match != null && !_components[i].destroyed) return match;
            }
            for (int c = 0; c < transform.childCount; c++)
            {
                T inChild = transform.GetChild(c).gameObject.GetComponentInChildren<T>();
                if (inChild != null) return inChild;
            }
            return null;
        }

        /// <summary>Depth-first pre-order (self components first, then each child's subtree), like Unity.</summary>
        public T[] GetComponentsInChildren<T>(bool includeInactive) where T : Component
        {
            List<T> found = new List<T>();
            CollectComponentsInChildren(found, includeInactive);
            return found.ToArray();
        }

        private void CollectComponentsInChildren<T>(List<T> found, bool includeInactive) where T : Component
        {
            if (destroyed) return;
            for (int i = 0; i < _components.Count; i++)
            {
                T match = _components[i] as T;
                if (match != null && !_components[i].destroyed) found.Add(match);
            }
            for (int c = 0; c < transform.childCount; c++)
            {
                Transform child = transform.GetChild(c);
                if (!includeInactive && !child.gameObject.activeSelf) continue;
                child.gameObject.CollectComponentsInChildren(found, includeInactive);
            }
        }

        public override string ToString()
        {
            return name + "#" + _nextId;
        }
    }

    public class Shader : Object
    {
        public static Shader Find(string shaderName)
        {
            if (shaderName == "Universal Render Pipeline/Lit" || shaderName == "Universal Render Pipeline/Simple Lit" || shaderName == "Standard")
            {
                Shader s = new Shader();
                s.name = shaderName;
                return s;
            }
            return null;
        }
    }

    public class Material : Object
    {
        public Shader shader;
        public Color color = Color.white;
        private readonly Dictionary<string, Color> _colors = new Dictionary<string, Color>();
        private readonly Dictionary<string, float> _floats = new Dictionary<string, float>();

        public Material(Shader shader)
        {
            this.shader = shader;
        }

        public bool HasProperty(string propertyName)
        {
            return propertyName == "_BaseColor" || propertyName == "_Color" || propertyName == "_Smoothness"
                || propertyName == "_Glossiness" || propertyName == "_Metallic" || propertyName == "_EmissionColor";
        }

        public void SetColor(string propertyName, Color value)
        {
            _colors[propertyName] = value;
            if (propertyName == "_BaseColor" || propertyName == "_Color") color = value;
        }

        public Color GetColor(string propertyName)
        {
            Color c;
            if (_colors.TryGetValue(propertyName, out c)) return c;
            return color;
        }

        public void SetFloat(string propertyName, float value)
        {
            _floats[propertyName] = value;
        }

        public float GetFloat(string propertyName)
        {
            float v;
            if (_floats.TryGetValue(propertyName, out v)) return v;
            return 0f;
        }
    }

    public class Mesh : Object
    {
        public Vector3[] vertices = new Vector3[0];
        public Vector3[] normals = new Vector3[0];
        public Vector2[] uv = new Vector2[0];
        public int subMeshCount;
        public int[][] subMeshTriangles = new int[0][];

        public void Clear()
        {
            vertices = new Vector3[0];
            normals = new Vector3[0];
            uv = new Vector2[0];
            subMeshTriangles = new int[0][];
            subMeshCount = 0;
        }

        public void SetVertices(Vector3[] inVertices)
        {
            vertices = inVertices == null ? new Vector3[0] : (Vector3[])inVertices.Clone();
        }

        public void SetNormals(Vector3[] inNormals)
        {
            normals = inNormals == null ? new Vector3[0] : (Vector3[])inNormals.Clone();
        }

        public void SetUVs(int channel, Vector2[] inUvs)
        {
            uv = inUvs == null ? new Vector2[0] : (Vector2[])inUvs.Clone();
        }

        public void SetTriangles(int[] triangles, int submesh)
        {
            if (submesh >= subMeshTriangles.Length)
            {
                int[][] grown = new int[Math.Max(submesh + 1, subMeshCount)][];
                for (int i = 0; i < subMeshTriangles.Length; i++) grown[i] = subMeshTriangles[i];
                for (int i = subMeshTriangles.Length; i < grown.Length; i++) grown[i] = new int[0];
                subMeshTriangles = grown;
            }
            subMeshTriangles[submesh] = triangles == null ? new int[0] : (int[])triangles.Clone();
            if (submesh + 1 > subMeshCount) subMeshCount = submesh + 1;
        }

        public void RecalculateBounds()
        {
        }

        public void RecalculateNormals()
        {
        }
    }

    public class MeshFilter : Component
    {
        public Mesh sharedMesh;

        public Mesh mesh
        {
            get { return sharedMesh; }
            set { sharedMesh = value; }
        }
    }

    public class MaterialPropertyBlock
    {
        private readonly Dictionary<string, Color> _colors = new Dictionary<string, Color>();

        public void SetColor(string propertyName, Color value)
        {
            _colors[propertyName] = value;
        }

        public Color GetColor(string propertyName)
        {
            Color c;
            return _colors.TryGetValue(propertyName, out c) ? c : new Color(0f, 0f, 0f, 0f);
        }

        public bool HasProperty(string propertyName)
        {
            return _colors.ContainsKey(propertyName);
        }

        public void Clear()
        {
            _colors.Clear();
        }

        internal void CopyFrom(MaterialPropertyBlock other)
        {
            _colors.Clear();
            if (other == null) return;
            foreach (KeyValuePair<string, Color> pair in other._colors) _colors[pair.Key] = pair.Value;
        }
    }

    public class Renderer : Component
    {
        public bool enabled = true;
        public UnityEngine.Rendering.ShadowCastingMode shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        public Bounds bounds = new Bounds(Vector3.zero, Vector3.zero);
        public Material sharedMaterial;
        public Material[] sharedMaterials = new Material[0];
        private readonly Dictionary<int, MaterialPropertyBlock> _blocks = new Dictionary<int, MaterialPropertyBlock>();

        public Material material
        {
            get { return sharedMaterial != null ? sharedMaterial : (sharedMaterials.Length > 0 ? sharedMaterials[0] : null); }
            set { sharedMaterial = value; }
        }

        public void SetPropertyBlock(MaterialPropertyBlock properties, int materialIndex)
        {
            if (properties == null)
            {
                _blocks.Remove(materialIndex);
                return;
            }
            MaterialPropertyBlock copy = new MaterialPropertyBlock();
            copy.CopyFrom(properties);
            _blocks[materialIndex] = copy;
        }

        public void GetPropertyBlock(MaterialPropertyBlock properties, int materialIndex)
        {
            if (properties == null) return;
            MaterialPropertyBlock stored;
            if (_blocks.TryGetValue(materialIndex, out stored)) properties.CopyFrom(stored);
            else properties.Clear();
        }
    }

    public class MeshRenderer : Renderer
    {
    }

    public class Collider : Component
    {
    }

    public enum LightType
    {
        Spot = 0,
        Directional = 1,
        Point = 2,
        Area = 3
    }

    public enum LightShadows
    {
        None = 0,
        Hard = 1,
        Soft = 2
    }

    public enum LightRenderMode
    {
        Auto = 0,
        ForcePixel = 1,
        ForceVertex = 2
    }

    /// <summary>HARNESS STUB of UnityEngine.Light — only what CharacterFillLight.Attach writes.</summary>
    public class Light : Behaviour
    {
        public LightType type = LightType.Point;
        public Color color = Color.white;
        public float intensity = 1f;
        public float range = 10f;
        public LightShadows shadows = LightShadows.Soft;
        public LightRenderMode renderMode = LightRenderMode.Auto;
    }

    public class CapsuleCollider : Collider
    {
        public float height;
        public float radius;
        public Vector3 center;
    }
}

namespace UnityEngine.Rendering
{
    /// <summary>HARNESS STUB of UnityEngine.Rendering.ShadowCastingMode (Renderer.shadowCastingMode).</summary>
    public enum ShadowCastingMode
    {
        Off = 0,
        On = 1,
        TwoSided = 2,
        ShadowsOnly = 3
    }
}

namespace UnityEngine.AI
{
    /// <summary>HARNESS STUB of NavMeshAgent — only what CharacterWalkAnimator.LateUpdate reads.</summary>
    public class NavMeshAgent : Behaviour
    {
        public Vector3 velocity;
        public bool isOnNavMesh = true;
        public bool isStopped;
    }
}

namespace Underlord.Gameplay
{
    /// <summary>HARNESS STUB of SaleResult (Scripts/Gameplay/City/SalePoint.cs): the `success` flag the NPC sale hook reads.</summary>
    public sealed class SaleResult
    {
        public bool success;
    }

    /// <summary>HARNESS STUB of DialogueRunner (Scripts/Gameplay/Dialogue/DialogueRunner.cs): only IsOpen is read by NpcCharacterPresenter.</summary>
    public sealed class DialogueRunner : MonoBehaviour
    {
        public bool IsOpen;
    }

    /// <summary>HARNESS STUB of SalePoint (Scripts/Gameplay/City/SalePoint.cs): ServePosition + the Sold event NpcCharacterPresenter hooks.</summary>
    public sealed class SalePoint : MonoBehaviour
    {
        public Vector3 ServePosition;
        public event Action<SaleResult> Sold;

        public void RaiseSold(SaleResult result)
        {
            Action<SaleResult> h = Sold;
            if (h != null) h(result);
        }
    }

    /// <summary>HARNESS STUB of NpcBrain (Scripts/Gameplay/AI/NpcBrain.cs) — only the type NpcCharacterPresenter looks up.</summary>
    public abstract class NpcBrain : MonoBehaviour
    {
    }

    /// <summary>HARNESS STUB of NpcPlayerProbe (NpcBrain.cs): no player camera in the harness -> null.</summary>
    internal static class NpcPlayerProbe
    {
        public static Transform Player { get { return null; } }
    }

    /// <summary>HARNESS STUB of the two NpcMovementRules helpers NpcCharacterPresenter.Update calls (same maths as the real file).</summary>
    public static class NpcMovementRules
    {
        public static float NormalizeYaw(float yawDeg)
        {
            if (float.IsNaN(yawDeg) || float.IsInfinity(yawDeg)) return 0f;
            double r = yawDeg % 360.0;
            if (r <= -180.0) r += 360.0;
            else if (r > 180.0) r -= 360.0;
            return (float)r;
        }

        public static float DeltaYaw(float currentYaw, float targetYaw)
        {
            return NormalizeYaw(NormalizeYaw(targetYaw) - NormalizeYaw(currentYaw));
        }

        public static float TurnStep(float currentYaw, float targetYaw, float degPerSec, float dt)
        {
            float cur = NormalizeYaw(currentYaw);
            if (!(dt > 0f)) return cur;
            float delta = DeltaYaw(cur, targetYaw);
            if (float.IsNaN(delta)) return cur;
            float max = degPerSec > 0f ? degPerSec * dt : 0f;
            if (float.IsNaN(max)) max = 0f;
            if (System.Math.Abs(delta) <= max) return NormalizeYaw(cur + delta);
            return NormalizeYaw(cur + (delta > 0f ? max : -max));
        }

        public static float YawToward(float fromX, float fromZ, float toX, float toZ)
        {
            double dx = (double)toX - fromX;
            double dz = (double)toZ - fromZ;
            if (System.Math.Abs(dx) < 1e-9 && System.Math.Abs(dz) < 1e-9) return 0f;
            return NormalizeYaw((float)(System.Math.Atan2(dx, dz) * 180.0 / System.Math.PI));
        }
    }
}

namespace Underlord.Gameplay.WorldUI
{
    /// <summary>
    /// HARNESS STUB of the real WorldTitleTag (Scripts/Gameplay/WorldUI/WorldTitleTag.cs is NOT compiled
    /// here — it pulls in WorldLabelStyle/UnityEngine.UI-free helpers). Models only what
    /// LieutenantRosterSpawner touches: Configure(title, subtitle, ...) + Title/Subtitle.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WorldTitleTag : MonoBehaviour
    {
        private string _title = string.Empty;
        private string _subtitle = string.Empty;

        public string Title { get { return _title; } set { _title = value ?? string.Empty; } }
        public string Subtitle { get { return _subtitle; } set { _subtitle = value ?? string.Empty; } }

        public void Configure(string title, string subtitle, float heightOffsetMetres = 0f, bool showPrompt = true, float promptRangeMetres = 3.4f)
        {
            _title = title ?? string.Empty;
            _subtitle = subtitle ?? string.Empty;
        }
    }
}

namespace Underlord.Gameplay.Characters.Nameplates
{
    /// <summary>
    /// HARNESS STUB of Lux's CharacterNameplate (the real file lives in Scripts/Gameplay/Characters/
    /// Nameplates/ and is NOT compiled here). Models only what ProceduralCharacter touches: Bind,
    /// SetText, DisplayText.
    /// </summary>
    public sealed class CharacterNameplate : MonoBehaviour
    {
        public string DisplayText { get; private set; } = string.Empty;
        public Transform CharacterRoot { get; private set; }
        public Transform HeadAnchor { get; private set; }
        public int BindCalls { get; private set; }
        public int SetTextCalls { get; private set; }

        public void Bind(string displayName, Transform anchor)
        {
            BindCalls++;
            HeadAnchor = anchor;
            SetText(displayName);
        }

        public void SetText(string displayName)
        {
            SetTextCalls++;
            DisplayText = displayName ?? string.Empty;
        }
    }

    /// <summary>
    /// HARNESS STUB of Lux's NameplateAttacher: same signatures (string overload + CharacterRecipe
    /// overload), same idempotent behaviour (one "Nameplate" child per character, re-used on repeat
    /// calls and re-bound), records every call.
    /// </summary>
    public static class NameplateAttacher
    {
        public const string NameplateObjectName = "Nameplate";
        public static readonly List<string> Calls = new List<string>();

        public static CharacterNameplate Attach(GameObject character, string displayName, Transform headAnchor, bool isPlayer = false, string roleFallback = null)
        {
            Calls.Add((character != null ? character.name : "<null>") + "|" + (displayName ?? "<null>") + "|" + (headAnchor != null ? headAnchor.gameObject.name : "<null>"));
            if (isPlayer || character == null) return null;

            CharacterNameplate plate = character.GetComponentInChildren<CharacterNameplate>(true);
            if (plate == null)
            {
                GameObject go = new GameObject(NameplateObjectName);
                go.transform.SetParent(character.transform, false);
                plate = go.AddComponent<CharacterNameplate>();
            }
            plate.Bind(displayName ?? string.Empty, headAnchor);
            return plate;
        }

        public static CharacterNameplate Attach(GameObject character, CharacterRecipe recipe, Transform headAnchor, bool isPlayer = false)
        {
            if (isPlayer || recipe == null || recipe.Archetype == CharacterArchetype.Player) return null;
            return Attach(character, recipe.DisplayName, headAnchor, false, CharacterNames.Fallback(recipe.Archetype));
        }
    }
}
