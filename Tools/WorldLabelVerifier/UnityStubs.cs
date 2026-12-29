// Hand-written UnityEngine stubs for the Lux T-061 world-label harness (dotnet 6 / C# 9).
// Surface used by WorldLabelStyle, WorldTitleTag, WorldLabelWidget, WorldLabelDirector and the real
// NameplateVisibility / NameplateSettings / CharacterNameplate files, with a transform hierarchy,
// component registry, fake-null destruction and real YXZ Euler maths for the billboard tests.
using System;
using System.Collections.Generic;
using System.Reflection;

namespace UnityEngine
{
    // ---------------- attributes ----------------
    [AttributeUsage(AttributeTargets.Field)] public sealed class SerializeField : Attribute { }
    [AttributeUsage(AttributeTargets.Field)] public sealed class HeaderAttribute : Attribute { public HeaderAttribute(string h) { } }
    [AttributeUsage(AttributeTargets.Field)] public sealed class TooltipAttribute : Attribute { public TooltipAttribute(string t) { } }
    [AttributeUsage(AttributeTargets.Class)] public sealed class DisallowMultipleComponent : Attribute { }
    [AttributeUsage(AttributeTargets.Class)] public sealed class AddComponentMenu : Attribute { public AddComponentMenu(string m) { } }
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)] public sealed class RequireComponent : Attribute { public RequireComponent(Type t) { } }

    // ---------------- enums ----------------
    public enum FontStyle { Normal = 0, Bold = 1, Italic = 2, BoldAndItalic = 3 }
    public enum TextAnchor { UpperLeft, UpperCenter, UpperRight, MiddleLeft, MiddleCenter, MiddleRight, LowerLeft, LowerCenter, LowerRight }
    public enum TextAlignment { Left, Center, Right }
    public enum TextureFormat { RGBA32 = 4 }
    public enum TextureWrapMode { Repeat = 0, Clamp = 1 }
    public enum FilterMode { Point = 0, Bilinear = 1, Trilinear = 2 }
    public enum FindObjectsInactive { Exclude = 0, Include = 1 }
    public enum FindObjectsSortMode { None = 0, InstanceID = 1 }

    // ---------------- math ----------------
    public static class Mathf
    {
        public const float PI = 3.14159265358979f;
        public const float Rad2Deg = 57.29578f;
        public const float Deg2Rad = 0.0174532924f;
        public const float Epsilon = 1e-5f;
        public static float Abs(float v) { return Math.Abs(v); }
        public static float Sqrt(float v) { return (float)Math.Sqrt(v); }
        public static float Atan2(float y, float x) { return (float)Math.Atan2(y, x); }
        public static float Sin(float v) { return (float)Math.Sin(v); }
        public static float Cos(float v) { return (float)Math.Cos(v); }
        public static float Clamp(float v, float a, float b) { return v < a ? a : (v > b ? b : v); }
        public static float Clamp01(float v) { return v < 0f ? 0f : (v > 1f ? 1f : v); }
        public static float Min(float a, float b) { return a < b ? a : b; }
        public static float Max(float a, float b) { return a > b ? a : b; }
    }

    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static Vector2 zero { get { return new Vector2(0f, 0f); } }
        public static bool operator ==(Vector2 a, Vector2 b) { return a.x == b.x && a.y == b.y; }
        public static bool operator !=(Vector2 a, Vector2 b) { return !(a == b); }
        public override bool Equals(object o) { return o is Vector2 && this == (Vector2)o; }
        public override int GetHashCode() { return x.GetHashCode() ^ y.GetHashCode(); }
        public override string ToString() { return "(" + x + ", " + y + ")"; }
    }

    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 zero { get { return new Vector3(0f, 0f, 0f); } }
        public static Vector3 one { get { return new Vector3(1f, 1f, 1f); } }
        public static Vector3 up { get { return new Vector3(0f, 1f, 0f); } }
        public static Vector3 down { get { return new Vector3(0f, -1f, 0f); } }
        public static Vector3 forward { get { return new Vector3(0f, 0f, 1f); } }
        public static Vector3 back { get { return new Vector3(0f, 0f, -1f); } }
        public static Vector3 right { get { return new Vector3(1f, 0f, 0f); } }
        public float magnitude { get { return (float)Math.Sqrt(x * x + y * y + z * z); } }
        public float sqrMagnitude { get { return x * x + y * y + z * z; } }
        public Vector3 normalized { get { float m = magnitude; return m > 1e-5f ? new Vector3(x / m, y / m, z / m) : zero; } }
        public static Vector3 operator +(Vector3 a, Vector3 b) { return new Vector3(a.x + b.x, a.y + b.y, a.z + b.z); }
        public static Vector3 operator -(Vector3 a, Vector3 b) { return new Vector3(a.x - b.x, a.y - b.y, a.z - b.z); }
        public static Vector3 operator -(Vector3 a) { return new Vector3(-a.x, -a.y, -a.z); }
        public static Vector3 operator *(Vector3 a, float d) { return new Vector3(a.x * d, a.y * d, a.z * d); }
        public static Vector3 operator *(float d, Vector3 a) { return new Vector3(a.x * d, a.y * d, a.z * d); }
        public static Vector3 operator /(Vector3 a, float d) { return new Vector3(a.x / d, a.y / d, a.z / d); }
        public static bool operator ==(Vector3 a, Vector3 b) { return a.x == b.x && a.y == b.y && a.z == b.z; }
        public static bool operator !=(Vector3 a, Vector3 b) { return !(a == b); }
        public override bool Equals(object o) { return o is Vector3 && this == (Vector3)o; }
        public override int GetHashCode() { return x.GetHashCode() ^ y.GetHashCode() ^ z.GetHashCode(); }
        public static float Dot(Vector3 a, Vector3 b) { return a.x * b.x + a.y * b.y + a.z * b.z; }
        public static float Distance(Vector3 a, Vector3 b) { return (a - b).magnitude; }
        public static Vector3 Min(Vector3 a, Vector3 b) { return new Vector3(Math.Min(a.x, b.x), Math.Min(a.y, b.y), Math.Min(a.z, b.z)); }
        public static Vector3 Max(Vector3 a, Vector3 b) { return new Vector3(Math.Max(a.x, b.x), Math.Max(a.y, b.y), Math.Max(a.z, b.z)); }
        public override string ToString() { return "(" + x + ", " + y + ", " + z + ")"; }
    }

    public struct Bounds
    {
        public Vector3 center;
        public Vector3 size;
        public Bounds(Vector3 center, Vector3 size) { this.center = center; this.size = size; }
        public Vector3 extents { get { return size * 0.5f; } }
        public Vector3 min { get { return center - extents; } }
        public Vector3 max { get { return center + extents; } }
    }

    public struct Color
    {
        public float r, g, b, a;
        public Color(float r, float g, float b, float a) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public Color(float r, float g, float b) { this.r = r; this.g = g; this.b = b; this.a = 1f; }
        public static Color white { get { return new Color(1f, 1f, 1f, 1f); } }
        public static Color black { get { return new Color(0f, 0f, 0f, 1f); } }
        public static Color clear { get { return new Color(0f, 0f, 0f, 0f); } }
        public static implicit operator Color(Color32 c) { return new Color(c.r / 255f, c.g / 255f, c.b / 255f, c.a / 255f); }
        public static implicit operator Color32(Color c)
        {
            return new Color32((byte)Math.Round(Mathf.Clamp01(c.r) * 255f), (byte)Math.Round(Mathf.Clamp01(c.g) * 255f),
                (byte)Math.Round(Mathf.Clamp01(c.b) * 255f), (byte)Math.Round(Mathf.Clamp01(c.a) * 255f));
        }
        public override string ToString() { return "RGBA(" + r + ", " + g + ", " + b + ", " + a + ")"; }
    }

    public struct Color32
    {
        public byte r, g, b, a;
        public Color32(byte r, byte g, byte b, byte a) { this.r = r; this.g = g; this.b = b; this.a = a; }
    }

    public struct Quaternion
    {
        public float x, y, z, w;
        public Quaternion(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public static Quaternion identity { get { return new Quaternion(0f, 0f, 0f, 1f); } }
        // Unity: rotation z, then x, then y  =>  q = qy * qx * qz
        public static Quaternion Euler(float xDeg, float yDeg, float zDeg)
        {
            double hx = xDeg * Math.PI / 360.0, hy = yDeg * Math.PI / 360.0, hz = zDeg * Math.PI / 360.0;
            Quaternion qx = new Quaternion((float)Math.Sin(hx), 0f, 0f, (float)Math.Cos(hx));
            Quaternion qy = new Quaternion(0f, (float)Math.Sin(hy), 0f, (float)Math.Cos(hy));
            Quaternion qz = new Quaternion(0f, 0f, (float)Math.Sin(hz), (float)Math.Cos(hz));
            return qy * qx * qz;
        }
        public static Quaternion operator *(Quaternion a, Quaternion b)
        {
            return new Quaternion(
                a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y,
                a.w * b.y - a.x * b.z + a.y * b.w + a.z * b.x,
                a.w * b.z + a.x * b.y - a.y * b.x + a.z * b.w,
                a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z);
        }
        public static Vector3 operator *(Quaternion q, Vector3 v)
        {
            float qx = q.x, qy = q.y, qz = q.z, qw = q.w;
            float ix = qw * v.x + qy * v.z - qz * v.y;
            float iy = qw * v.y + qz * v.x - qx * v.z;
            float iz = qw * v.z + qx * v.y - qy * v.x;
            float iw = -qx * v.x - qy * v.y - qz * v.z;
            return new Vector3(
                ix * qw + iw * -qx + iy * -qz - iz * -qy,
                iy * qw + iw * -qy + iz * -qx - ix * -qz,
                iz * qw + iw * -qz + ix * -qy - iy * -qx);
        }
        public override string ToString() { return "Q(" + x + ", " + y + ", " + z + ", " + w + ")"; }
    }

    // ---------------- object model ----------------
    public class Object
    {
        public string name = string.Empty;
        private bool _destroyed;
        private static readonly List<Object> s_all = new List<Object>();

        public static bool IsNull(Object o) { return ReferenceEquals(o, null) || o._destroyed; }
        public static bool operator ==(Object a, Object b)
        {
            bool an = IsNull(a), bn = IsNull(b);
            if (an && bn) return true;
            if (an || bn) return false;
            return ReferenceEquals(a, b);
        }
        public static bool operator !=(Object a, Object b) { return !(a == b); }
        public override bool Equals(object other)
        {
            Object o = other as Object;
            if (other == null) return _destroyed;
            return o != null && this == o;
        }
        public override int GetHashCode() { return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this); }

        internal static void Register(Object o) { s_all.Add(o); }
        internal static void Unregister(Object o) { for (int i = s_all.Count - 1; i >= 0; i--) if (ReferenceEquals(s_all[i], o)) { s_all.RemoveAt(i); return; } }
        internal static void ResetRegistry() { s_all.Clear(); }
        internal bool StubDestroyed { get { return _destroyed; } }

        public static void Destroy(Object o)
        {
            if (IsNull(o)) return;
            s_all.Remove(o);
            o._destroyed = true;
        }

        // Unity 6000.7.1f1 metadata (ikdasm on UnityEngine.CoreModule.dll): the overloads WITHOUT a
        // FindObjectsSortMode parameter are the non-obsolete ones; the sort-mode overloads and both
        // FindFirstObjectByType overloads carry [Obsolete]. The stubs mirror that with [Obsolete] so the
        // harness build (TreatWarningsAsErrors) catches any regression.
        [Obsolete("FindObjectsByType with FindObjectsSortMode parameter has been deprecated. Use FindObjectsByType<T>() or FindObjectsByType<T>(FindObjectsInactive) instead.")]
        public static T[] FindObjectsByType<T>(FindObjectsInactive findObjectsInactive, FindObjectsSortMode sortMode) where T : Object
        {
            return FindObjectsByType<T>(findObjectsInactive);
        }

        public static T[] FindObjectsByType<T>() where T : Object
        {
            return FindObjectsByType<T>(FindObjectsInactive.Exclude);
        }

        public static T[] FindObjectsByType<T>(FindObjectsInactive findObjectsInactive) where T : Object
        {
            List<T> found = new List<T>();
            Object[] snapshot = s_all.ToArray();
            for (int i = 0; i < snapshot.Length; i++)
            {
                Object o = snapshot[i];
                if (o == null) continue;
                T t = o as T;
                if (t == null) continue;
                if (findObjectsInactive == FindObjectsInactive.Exclude)
                {
                    GameObject go = StubGameObject(o);
                    if (go != null && !go.activeInHierarchy) continue;
                }
                found.Add(t);
            }
            return found.ToArray();
        }

        [Obsolete("FindFirstObjectByType has been deprecated because it relies on instance ID ordering. Use FindAnyObjectByType instead, which does not depend on ordering.")]
        public static T FindFirstObjectByType<T>() where T : Object
        {
            return FindAnyObjectByType<T>(FindObjectsInactive.Exclude);
        }

        [Obsolete("FindFirstObjectByType has been deprecated because it relies on instance ID ordering. Use FindAnyObjectByType instead, which does not depend on ordering.")]
        public static T FindFirstObjectByType<T>(FindObjectsInactive findObjectsInactive) where T : Object
        {
            return FindAnyObjectByType<T>(findObjectsInactive);
        }

        public static T FindAnyObjectByType<T>() where T : Object
        {
            return FindAnyObjectByType<T>(FindObjectsInactive.Exclude);
        }

        public static T FindAnyObjectByType<T>(FindObjectsInactive findObjectsInactive) where T : Object
        {
            T[] all = FindObjectsByType<T>(findObjectsInactive);
            return all.Length > 0 ? all[0] : null;
        }

        private static GameObject StubGameObject(Object o)
        {
            GameObject go = o as GameObject;
            if (go != null) return go;
            Component c = o as Component;
            return c != null ? c.gameObject : null;
        }

        public override string ToString() { return string.IsNullOrEmpty(name) ? GetType().Name : name; }
    }

    public class Component : Object
    {
        public GameObject gameObject;
        public Transform transform { get { return gameObject.transform; } }
        public T GetComponent<T>() where T : class { return gameObject.GetComponent<T>(); }
        public T GetComponentInChildren<T>(bool includeInactive = false) where T : class { return gameObject.GetComponentInChildren<T>(includeInactive); }
        public T[] GetComponentsInChildren<T>(bool includeInactive = false) where T : class { return gameObject.GetComponentsInChildren<T>(includeInactive); }
        public T GetComponentInParent<T>(bool includeInactive = false) where T : class
        {
            for (Transform t = transform; t != null; t = t.parent)
            {
                if (!includeInactive && !t.gameObject.activeInHierarchy) continue;
                T c = t.gameObject.GetComponent<T>();
                if (c != null) return c;
            }
            return null;
        }
    }

    public class Behaviour : Component
    {
        private bool _enabled = true;
        public bool enabled
        {
            get { return _enabled; }
            set
            {
                if (_enabled == value) return;
                _enabled = value;
                if (gameObject != null && gameObject.activeInHierarchy)
                    StubLifecycle.Call(this, value ? "OnEnable" : "OnDisable");
            }
        }
    }

    public class MonoBehaviour : Behaviour { }

    public class Transform : Component
    {
        public Transform parent;
        public readonly List<Transform> children = new List<Transform>();
        private Vector3 _position;
        private Quaternion _rotation = Quaternion.identity;
        private Vector3 _localPosition;
        private Vector3 _localScale = Vector3.one;

        // instrumentation for the "no writes in steady state" tests
        public int PositionWriteCount, RotationWriteCount, LocalPositionWriteCount, LocalScaleWriteCount;

        public int childCount { get { return children.Count; } }
        public Transform GetChild(int i) { return children[i]; }
        public Vector3 position { get { return _position; } set { _position = value; PositionWriteCount++; } }
        public Quaternion rotation { get { return _rotation; } set { _rotation = value; RotationWriteCount++; } }
        public Vector3 localPosition { get { return _localPosition; } set { _localPosition = value; LocalPositionWriteCount++; } }
        public Vector3 localScale { get { return _localScale; } set { _localScale = value; LocalScaleWriteCount++; } }
        public Vector3 forward { get { return _rotation * Vector3.forward; } }
        public Vector3 up { get { return _rotation * Vector3.up; } }
        public Vector3 right { get { return _rotation * Vector3.right; } }
        public Vector3 lossyScale
        {
            get
            {
                if (parent == null) return _localScale;
                Vector3 p = parent.lossyScale;
                return new Vector3(p.x * _localScale.x, p.y * _localScale.y, p.z * _localScale.z);
            }
        }
        public Transform root { get { return parent == null ? this : parent.root; } }

        public void SetParent(Transform p, bool worldPositionStays = true)
        {
            if (parent != null) parent.children.Remove(this);
            parent = p;
            if (p != null) p.children.Add(this);
        }

        public bool IsChildOf(Transform p)
        {
            for (Transform t = this; t != null; t = t.parent) if (t == p) return true;
            return false;
        }
    }

    public class GameObject : Object
    {
        public int layer;
        public Transform transform;
        public bool activeSelf = true;
        private readonly List<Component> _components = new List<Component>();
        public static int CreatedCount;

        public bool activeInHierarchy
        {
            get
            {
                if (!activeSelf) return false;
                return transform.parent == null || transform.parent.gameObject.activeInHierarchy;
            }
        }

        public GameObject(string name = "GameObject")
        {
            this.name = name;
            CreatedCount++;
            Register(this);
            transform = new Transform();
            transform.gameObject = this;
            transform.name = name;
            _components.Add(transform);
            Register(transform);
        }

        public T AddComponent<T>() where T : Component, new()
        {
            // RequireComponent-like behaviour: TextMesh auto-adds MeshFilter + MeshRenderer.
            if (typeof(T) == typeof(TextMesh))
            {
                if (GetComponent<MeshRenderer>() == null) AddRaw(new MeshRenderer());
                if (GetComponent<MeshFilter>() == null) AddRaw(new MeshFilter());
            }
            T c = new T();
            c.gameObject = this;
            c.name = name;
            _components.Add(c);
            Register(c);
            TextMesh tm = c as TextMesh;
            if (tm != null) tm.StubInit();
            if (activeInHierarchy)
            {
                StubLifecycle.Call(c, "Awake");
                Behaviour b = c as Behaviour;
                if (b == null || b.enabled) StubLifecycle.Call(c, "OnEnable");
            }
            return c;
        }

        private void AddRaw(Component c)
        {
            c.gameObject = this;
            c.name = name;
            _components.Add(c);
            Register(c);
        }

        public T GetComponent<T>() where T : class
        {
            for (int i = 0; i < _components.Count; i++)
            {
                if (_components[i].StubDestroyed) continue;
                T t = _components[i] as T;
                if (t != null) return t;
            }
            return null;
        }

        public T GetComponentInChildren<T>(bool includeInactive = false) where T : class
        {
            if (!includeInactive && !activeInHierarchy) return null;
            T own = GetComponent<T>();
            if (own != null) return own;
            for (int i = 0; i < transform.children.Count; i++)
            {
                Transform ch = transform.children[i];
                if (!includeInactive && !ch.gameObject.activeInHierarchy) continue;
                T r = ch.gameObject.GetComponentInChildren<T>(includeInactive);
                if (r != null) return r;
            }
            return null;
        }

        public T[] GetComponentsInChildren<T>(bool includeInactive = false) where T : class
        {
            List<T> found = new List<T>();
            Collect(found, includeInactive);
            return found.ToArray();
        }

        private void Collect<T>(List<T> found, bool includeInactive) where T : class
        {
            if (!includeInactive && !activeInHierarchy) return;
            for (int i = 0; i < _components.Count; i++)
            {
                if (_components[i].StubDestroyed) continue;
                T t = _components[i] as T;
                if (t != null) found.Add(t);
            }
            for (int i = 0; i < transform.children.Count; i++)
                transform.children[i].gameObject.Collect(found, includeInactive);
        }

        public void SetActive(bool value)
        {
            if (activeSelf == value) return;
            bool was = activeInHierarchy;
            activeSelf = value;
            bool now = activeInHierarchy;
            if (was == now) return;
            ToggleComponents(now);
        }

        private void ToggleComponents(bool now)
        {
            for (int i = 0; i < _components.Count; i++)
            {
                Behaviour b = _components[i] as Behaviour;
                if (b != null && !b.enabled) continue;
                StubLifecycle.Call(_components[i], now ? "OnEnable" : "OnDisable");
            }
            for (int i = 0; i < transform.children.Count; i++)
                transform.children[i].gameObject.ToggleComponents(now);
        }

        /// <summary>Stub-only: run LateUpdate on every MonoBehaviour under this GameObject (what Unity does each frame).</summary>
        public void TickLateUpdate()
        {
            if (!activeInHierarchy) return;
            for (int i = 0; i < _components.Count; i++)
                if (_components[i] is MonoBehaviour && !_components[i].StubDestroyed) StubLifecycle.Call(_components[i], "LateUpdate");
            for (int i = 0; i < transform.children.Count; i++)
                transform.children[i].gameObject.TickLateUpdate();
        }
    }

    public class Renderer : Component
    {
        public bool enabled = true;
        public int sortingOrder;
        public Material sharedMaterial;
        public bool receiveShadows = true;
        public UnityEngine.Rendering.ShadowCastingMode shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        public Material material { get { return sharedMaterial; } set { sharedMaterial = value; } }
    }

    public class MeshRenderer : Renderer { }

    public class MeshFilter : Component
    {
        public Mesh sharedMesh;
    }

    public class Mesh : Object
    {
        private Vector3[] _vertices = new Vector3[0];
        private Vector2[] _uv = new Vector2[0];
        private int[] _triangles = new int[0];
        public Bounds bounds;
        public int VerticesWriteCount, UvWriteCount, TrianglesWriteCount, RecalculateBoundsCallCount;
        public Vector3[] vertices { get { return _vertices; } set { _vertices = (Vector3[])(value ?? new Vector3[0]).Clone(); VerticesWriteCount++; } }
        public Vector2[] uv { get { return _uv; } set { _uv = (Vector2[])(value ?? new Vector2[0]).Clone(); UvWriteCount++; } }
        public int[] triangles { get { return _triangles; } set { _triangles = (int[])(value ?? new int[0]).Clone(); TrianglesWriteCount++; } }
        public int vertexCount { get { return _vertices == null ? 0 : _vertices.Length; } }
        public void RecalculateBounds()
        {
            RecalculateBoundsCallCount++;
            if (vertices == null || vertices.Length == 0) { bounds = new Bounds(Vector3.zero, Vector3.zero); return; }
            Vector3 min = vertices[0], max = vertices[0];
            for (int i = 1; i < vertices.Length; i++) { min = Vector3.Min(min, vertices[i]); max = Vector3.Max(max, vertices[i]); }
            bounds = new Bounds((min + max) * 0.5f, max - min);
        }
        public void Clear() { _vertices = new Vector3[0]; _uv = new Vector2[0]; _triangles = new int[0]; bounds = new Bounds(Vector3.zero, Vector3.zero); }
    }

    public class TextMesh : Component
    {
        private string _text = string.Empty;
        private float _characterSize = 1f;
        private int _fontSize;
        private Color _color = Color.white;
        public Font font;
        public FontStyle fontStyle = FontStyle.Normal;
        public TextAnchor anchor = TextAnchor.UpperLeft;
        public TextAlignment alignment = TextAlignment.Left;
        public bool richText;
        public static bool BuildMeshBounds = true;
        public int ColorWriteCount;
        public int TextWriteCount;

        public string text
        {
            get { return _text; }
            set { if (value == null) value = string.Empty; _text = value; TextWriteCount++; Rebuild(); }
        }
        public int fontSize { get { return _fontSize; } set { _fontSize = value; Rebuild(); } }
        public float characterSize { get { return _characterSize; } set { _characterSize = value; Rebuild(); } }
        public Color color { get { return _color; } set { _color = value; ColorWriteCount++; } }

        internal void StubInit()
        {
            MeshFilter mf = GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh == null) mf.sharedMesh = new Mesh();
            Rebuild();
        }

        public void Rebuild()
        {
            MeshFilter mf = GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return;
            Mesh m = mf.sharedMesh;
            if (!BuildMeshBounds || _text.Length == 0 || _characterSize <= 0f || _fontSize <= 0)
            {
                m.bounds = new Bounds(Vector3.zero, Vector3.zero);
                return;
            }
            float h = _characterSize * _fontSize * 0.13f;
            float w = _text.Length * _characterSize * _fontSize * 0.06f;
            m.bounds = new Bounds(Vector3.zero, new Vector3(w, h, 0f));
        }
    }

    public class Collider : Component
    {
        public bool enabled = true;
        public Bounds bounds;
    }

    public class BoxCollider : Collider { }
    public class CapsuleCollider : Collider { }

    public class Texture : Object
    {
        public int width, height;
        public TextureWrapMode wrapMode;
        public FilterMode filterMode;
    }

    public class Texture2D : Texture
    {
        public TextureFormat format;
        public bool mipChain;
        public Color[] pixels;
        public bool applied;
        public bool noLongerReadable;

        public Texture2D(int width, int height, TextureFormat format, bool mipChain)
        {
            this.width = width;
            this.height = height;
            this.format = format;
            this.mipChain = mipChain;
            pixels = new Color[width * height];
        }
        public void SetPixels(Color[] p) { pixels = (Color[])(p ?? new Color[0]).Clone(); }
        public void Apply(bool updateMipmaps, bool makeNoLongerReadable) { applied = true; noLongerReadable = makeNoLongerReadable; }
        public Color GetPixel(int x, int y) { return pixels[y * width + x]; }
    }

    public class Shader : Object
    {
        public string[] properties;
        public static bool FindEnabled = true;
        public static readonly HashSet<string> Disabled = new HashSet<string>();
        public static Shader Find(string name)
        {
            if (!FindEnabled || Disabled.Contains(name)) return null;
            if (name == "Universal Render Pipeline/Unlit")
                return new Shader { name = name, properties = new[] { "_BaseMap", "_BaseColor", "_Surface", "_Blend", "_SrcBlend", "_DstBlend", "_ZWrite", "_Cull" } };
            if (name == "Unlit/Transparent")
                return new Shader { name = name, properties = new[] { "_MainTex" } };
            if (name == "Sprites/Default" || name == "UI/Default")
                return new Shader { name = name, properties = new[] { "_MainTex", "_Color" } };
            return null;
        }
    }

    public class Material : Object
    {
        public Shader shader;
        public int renderQueue;
        public readonly HashSet<string> allProperties = new HashSet<string>();
        public readonly Dictionary<string, float> floats = new Dictionary<string, float>();
        public readonly Dictionary<string, Texture> textures = new Dictionary<string, Texture>();
        public readonly Dictionary<string, Color> colors = new Dictionary<string, Color>();
        public readonly HashSet<string> keywords = new HashSet<string>();

        public Material(Shader shader)
        {
            this.shader = shader;
            if (shader != null && shader.properties != null)
                for (int i = 0; i < shader.properties.Length; i++) allProperties.Add(shader.properties[i]);
        }
        public bool HasProperty(string name) { return allProperties.Contains(name); }
        public void SetFloat(string name, float v) { floats[name] = v; }
        public void SetTexture(string name, Texture t) { textures[name] = t; }
        public void SetColor(string name, Color c) { colors[name] = c; }
        public void EnableKeyword(string k) { keywords.Add(k); }
        public void DisableKeyword(string k) { keywords.Remove(k); }
        public Texture mainTexture { get { Texture t; return textures.TryGetValue("_MainTex", out t) ? t : null; } }
    }

    // Unity's Font.material is the glyph atlas material (read by WorldLabelWidget.CreateTextMaterial for its _MainTex).
    public class Font : Object { public Material material; }

    public class Camera : Behaviour
    {
        public static Camera main;
        public float fieldOfView = 60f;
    }

    public static class Debug
    {
        public static int WarningCount;
        public static string LastWarning;
        public static void Log(object m) { }
        public static void LogWarning(object m) { WarningCount++; LastWarning = m == null ? null : m.ToString(); }
        public static void LogWarning(object m, Object context) { LogWarning(m); }
        public static void LogError(object m) { Console.WriteLine("LogError: " + m); }
    }

    public static class Time
    {
        public static float time;
        public static float unscaledTime;
        public static float deltaTime = 0.016f;
    }

    public static class Resources
    {
        /// <summary>Test hook: if set, replaces GetBuiltinResource.</summary>
        public static Func<string, Font> Handler;
        public static T GetBuiltinResource<T>(string path) where T : Object
        {
            if (Handler != null) return Handler(path) as T;
            if (path == "LegacyRuntime.ttf")
            {
                Font f = new Font();
                f.name = path;
                return f as T;
            }
            throw new ArgumentException(path + " is not a valid built in resource");
        }
    }

    public static class StubLifecycle
    {
        public static void Call(object target, string method)
        {
            if (target == null) return;
            MethodInfo mi = target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (mi == null || mi.GetParameters().Length != 0) return;
            try { mi.Invoke(target, null); }
            catch (TargetInvocationException e) { throw e.InnerException ?? e; }
        }
    }
}

namespace UnityEngine.Rendering
{
    public enum ShadowCastingMode { Off = 0, On = 1, TwoSided = 2, ShadowsOnly = 3 }
    public enum BlendMode { Zero = 0, One = 1, DstColor = 2, SrcColor = 3, OneMinusDstColor = 4, SrcAlpha = 5, OneMinusSrcColor = 6, DstAlpha = 7, OneMinusDstAlpha = 8, SrcAlphaSaturate = 9, OneMinusSrcAlpha = 10 }
    public enum CullMode { Off = 0, Front = 1, Back = 2 }
}
