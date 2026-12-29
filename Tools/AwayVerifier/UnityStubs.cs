using System;
using System.Collections.Generic;
using System.Reflection;

// Minimal UnityEngine / uGUI / UiKit / UIScreenStack stubs for compiling the REAL
// Scripts/UI/AwayDigestUI.cs offline (no Unity Editor on this machine). Only the members
// AwayDigestUI + AwayDigestFormat touch are modelled; behaviour is just enough to assert the
// digest's decision-block state (node tree, texts, rects, button listeners, key handling).

namespace UnityEngine
{
    public enum FindObjectsInactive { Exclude = 0, Include = 1 }
    public enum TextAnchor { UpperLeft, UpperCenter, UpperRight, MiddleLeft, MiddleCenter, MiddleRight, LowerLeft, LowerCenter, LowerRight }
    public enum FontStyle { Normal = 0, Bold = 1, Italic = 2, BoldAndItalic = 3 }
    public enum HorizontalWrapMode { Wrap, Overflow }
    public enum VerticalWrapMode { Truncate, Overflow }
    public enum KeyCode { None = 0, Return = 13, Escape = 27, Space = 32, KeypadEnter = 271, Alpha1 = 49, Alpha2 = 50, Keypad1 = 257, Keypad2 = 258 }

    [AttributeUsage(AttributeTargets.Field)]
    public sealed class SerializeFieldAttribute : Attribute { }
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class HeaderAttribute : Attribute { public HeaderAttribute(string header) { } }
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class TooltipAttribute : Attribute { public TooltipAttribute(string tooltip) { } }

    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static Vector2 zero { get { return new Vector2(0f, 0f); } }
        public static Vector2 one { get { return new Vector2(1f, 1f); } }
    }

    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 one { get { return new Vector3(1f, 1f, 1f); } }
    }

    public struct Color
    {
        public float r, g, b, a;
        public Color(float r, float g, float b, float a = 1f) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color white { get { return new Color(1f, 1f, 1f, 1f); } }
    }

    public class Object
    {
        public string name = "";
        public static T[] FindObjectsByType<T>(FindObjectsInactive inactive) where T : Object { return new T[0]; }
    }

    public class Component : Object
    {
        public GameObject gameObject;
        public Transform transform { get { return gameObject != null ? gameObject.transform : null; } }
        public T GetComponent<T>() where T : Component { return gameObject != null ? gameObject.GetComponent<T>() : null; }
    }

    public class Behaviour : Component { public bool enabled = true; }

    public class CanvasGroup : Behaviour
    {
        public float alpha = 1f;
        public bool interactable = true;
        public bool blocksRaycasts = true;
    }

    public class MonoBehaviour : Behaviour { }

    public class Transform : Component
    {
        public Transform parent;
        public readonly List<Transform> children = new List<Transform>();
        public Vector3 localScale = Vector3.one;
        public int childCount { get { return children.Count; } }
        public Transform GetChild(int index) { return index >= 0 && index < children.Count ? children[index] : null; }
        public void SetParent(Transform p, bool worldPositionStays)
        {
            if (parent != null) parent.children.Remove(this);
            parent = p;
            if (p != null) p.children.Add(this);
        }
        public Transform Find(string n)
        {
            for (int i = 0; i < children.Count; i++) if (children[i] != null && children[i].gameObject != null && children[i].gameObject.name == n) return children[i];
            return null;
        }
    }

    public class RectTransform : Transform
    {
        public Vector2 anchorMin = new Vector2(0.5f, 0.5f);
        public Vector2 anchorMax = new Vector2(0.5f, 0.5f);
        public Vector2 pivot = new Vector2(0.5f, 0.5f);
        public Vector2 anchoredPosition = Vector2.zero;
        public Vector2 sizeDelta = Vector2.zero;
        public Vector2 offsetMin = Vector2.zero;
        public Vector2 offsetMax = Vector2.zero;
    }

    public class GameObject : Object
    {
        private readonly List<Component> _components = new List<Component>();
        public Transform transform;
        public bool activeSelf = true;

        public GameObject(string name, params Type[] components)
        {
            this.name = name ?? "";
            bool rect = false;
            if (components != null) for (int i = 0; i < components.Length; i++) if (components[i] == typeof(RectTransform)) rect = true;
            Transform t = rect ? (Transform)new RectTransform() : new Transform();
            t.gameObject = this;
            t.name = this.name;
            transform = t;
            if (components != null)
                for (int i = 0; i < components.Length; i++) if (components[i] != typeof(RectTransform) && typeof(Component).IsAssignableFrom(components[i])) Add(components[i]);
        }

        public void SetActive(bool value) { activeSelf = value; }

        public T AddComponent<T>() where T : Component { return (T)Add(typeof(T)); }

        public Component Add(Type type)
        {
            Component c = (Component)Activator.CreateInstance(type, true);
            c.gameObject = this;
            if (string.IsNullOrEmpty(c.name)) c.name = name;
            _components.Add(c);
            Invoke(c, "Awake");
            Invoke(c, "OnEnable");
            return c;
        }

        public T GetComponent<T>() where T : Component
        {
            for (int i = 0; i < _components.Count; i++) { T t = _components[i] as T; if (t != null) return t; }
            return null;
        }

        public static void Invoke(object target, string method)
        {
            if (target == null) return;
            MethodInfo m = target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
            if (m != null) m.Invoke(target, null);
        }
    }

    public static class Application
    {
        public static bool isBatchMode = false;
        public static bool isPlaying = true;
    }

    public static class Time
    {
        public static int frameCount = 1;
        public static float timeScale = 1f;
        public static float unscaledDeltaTime = 0f;
    }

    public static class Debug
    {
        public static readonly List<string> Warnings = new List<string>();
        public static void LogWarning(object m) { Warnings.Add(m != null ? m.ToString() : ""); }
        public static void LogError(object m) { Warnings.Add(m != null ? m.ToString() : ""); }
        public static void Log(object m) { }
    }

    public static class Input
    {
        /// <summary>Harness key state: KeyDown(k) true while the key is "pressed" this frame.</summary>
        public static Func<KeyCode, bool> Down;
        public static bool GetKeyDown(KeyCode key) { return Down != null && Down(key); }
    }
}

namespace UnityEngine.Events
{
    public delegate void UnityAction();

    public class UnityEvent
    {
        private readonly List<UnityAction> _listeners = new List<UnityAction>();
        public void AddListener(UnityAction call) { if (call != null && !_listeners.Contains(call)) _listeners.Add(call); }
        public void RemoveListener(UnityAction call) { _listeners.Remove(call); }
        public int ListenerCount { get { return _listeners.Count; } }
        public void Invoke() { UnityAction[] copy = _listeners.ToArray(); for (int i = 0; i < copy.Length; i++) copy[i](); }
    }
}

namespace UnityEngine.EventSystems
{
    public class PointerEventData { }
    public interface IPointerEnterHandler { void OnPointerEnter(PointerEventData eventData); }
    public interface IPointerExitHandler { void OnPointerExit(PointerEventData eventData); }
}

namespace UnityEngine.UI
{
    using UnityEngine.Events;

    public class Sprite : UnityEngine.Object { }

    public class Graphic : UnityEngine.MonoBehaviour
    {
        public Color color = Color.white;
        public bool raycastTarget = false;
        public RectTransform rectTransform { get { return gameObject != null ? gameObject.transform as RectTransform : null; } }
    }

    public class Text : Graphic
    {
        public string text = "";
        public int fontSize = 14;
        public FontStyle fontStyle = FontStyle.Normal;
        public TextAnchor alignment = TextAnchor.UpperLeft;
        public HorizontalWrapMode horizontalOverflow = HorizontalWrapMode.Wrap;
        public VerticalWrapMode verticalOverflow = VerticalWrapMode.Truncate;
    }

    public class Image : Graphic
    {
        public Sprite sprite;
    }

    public class Button : UnityEngine.MonoBehaviour
    {
        public Graphic targetGraphic;
        public bool interactable = true;
        public readonly UnityEvent onClick = new UnityEvent();
    }
}

namespace Underlord.UI
{
    using UnityEngine;
    using UnityEngine.UI;

    /// <summary>Stub of AccessibilityState (SettingsFormat.cs): only CameraBob is read by UiTransition (reduced motion).</summary>
    public static class AccessibilityState
    {
        public static bool CameraBob = true;
    }

    /// <summary>Stub of the real UiKit (Scripts/UI/UiKit.cs): same signatures, plain node creation + rect math.</summary>
    public static class UiKit
    {
        public static Color Bg { get { return new Color(0.06f, 0.05f, 0.05f, 1f); } }
        public static Color Panel { get { return new Color(0.08f, 0.07f, 0.06f, 0.92f); } }
        public static Color Panel2 { get { return new Color(0.11f, 0.09f, 0.08f, 0.95f); } }
        public static Color Line { get { return new Color(0.23f, 0.20f, 0.17f, 1f); } }
        public static Color Cream { get { return new Color(0.96f, 0.95f, 0.90f, 1f); } }
        public static Color Amber { get { return new Color(1f, 0.82f, 0.48f, 1f); } }
        public static Color Muted { get { return new Color(0.75f, 0.78f, 0.85f, 1f); } }
        public static Color Red { get { return new Color(1f, 0.60f, 0.55f, 1f); } }
        public static Color Green { get { return new Color(0.60f, 0.84f, 0.63f, 1f); } }
        public static Color Ink { get { return new Color(0.08f, 0.07f, 0.06f, 1f); } }
        public static Color Dim { get { return new Color(0f, 0f, 0f, 0.55f); } }
        public static Color PanelOpaque { get { return new Color(0.08f, 0.07f, 0.06f, 0.96f); } }

        private static readonly Sprite S = new Sprite();
        public static Sprite Round16() { return S; }
        public static Sprite Round8() { return S; }
        public static Sprite Pill() { return S; }
        public static Sprite Outline16() { return S; }

        public static void Style(Image img, Sprite sprite, Color color, bool raycastTarget = false)
        {
            if (img == null) return;
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = raycastTarget;
        }

        public static void Style(Text text, Color color) { if (text != null) text.color = color; }

        public static GameObject NewUiObject(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            if (go.transform != null && parent != null) go.transform.SetParent(parent, false);
            return go;
        }

        public static RectTransform RectOf(GameObject go)
        {
            if (go == null) return null;
            return go.transform as RectTransform;
        }

        public static void Stretch(RectTransform rt, float left = 0f, float top = 0f, float right = 0f, float bottom = 0f)
        {
            if (rt == null) return;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        public static void Place(RectTransform rt, float ax, float ay, float px, float py, float x, float y, float w, float h)
        {
            if (rt == null) return;
            rt.anchorMin = new Vector2(ax, ay);
            rt.anchorMax = new Vector2(ax, ay);
            rt.pivot = new Vector2(px, py);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        public static Image MakeImage(Transform parent, string name, Sprite sprite, Color color, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 offsetMin, Vector2 offsetMax, bool raycastTarget = false)
        {
            GameObject go = NewUiObject(name, parent);
            RectTransform rt = RectOf(go);
            if (rt != null)
            {
                rt.anchorMin = anchorMin;
                rt.anchorMax = anchorMax;
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.offsetMin = offsetMin;
                rt.offsetMax = offsetMax;
            }
            Image img = go.AddComponent<Image>();
            Style(img, sprite, color, raycastTarget);
            return img;
        }

        public static Image MakeStretchedImage(Transform parent, string name, Sprite sprite, Color color, bool raycastTarget = false)
        {
            return MakeImage(parent, name, sprite, color, Vector2.zero, new Vector2(1f, 1f), Vector2.zero, Vector2.zero, raycastTarget);
        }

        public static Image MakeSizedImage(Transform parent, string name, Sprite sprite, Color color,
            float ax, float ay, float px, float py, float x, float y, float width, float height, bool raycastTarget = false)
        {
            GameObject go = NewUiObject(name, parent);
            Place(RectOf(go), ax, ay, px, py, x, y, width, height);
            Image img = go.AddComponent<Image>();
            Style(img, sprite, color, raycastTarget);
            return img;
        }

        public static Text MakeText(Transform parent, string name, string content, int fontSize, Color color, bool bold, TextAnchor alignment,
            float ax, float ay, float px, float py, float x, float y, float w, float h, bool wrap = false)
        {
            GameObject go = NewUiObject(name, parent);
            Place(RectOf(go), ax, ay, px, py, x, y, w, h);
            Text text = go.AddComponent<Text>();
            text.fontSize = fontSize;
            text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            text.alignment = alignment;
            text.color = color;
            text.text = content ?? "";
            text.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }
    }

    /// <summary>Stub of BootSplashUI (AwayDigestUI only reads Enabled / BootedThisSession / IsVisible / IsPlaying / static finder).</summary>
    public class BootSplashUI : MonoBehaviour
    {
        public static bool Enabled = false;
        public static bool BootedThisSession = false;
        public bool IsVisible { get { return false; } }
        public bool IsPlaying { get { return false; } }
    }

    /// <summary>Stub of TitleScreenUI (AwayDigestUI only reads IsVisible from FindObjectsByType).</summary>
    public class TitleScreenUI : MonoBehaviour
    {
        public bool IsVisible { get { return false; } }
    }

    /// <summary>
    /// Stub of the Unity UIScreenStack shell (Scripts/UI/UIScreenStack.cs): delegates to the REAL
    /// pure UIScreenStackCore in UIScreenRules.cs, plus the ClosedThisFrame flag and Apply no-op.
    /// </summary>
    public static class UIScreenStack
    {
        private static int _seenCloseCounter;
        public static int LastClosedFrame = -1;

        private static UIScreenStackCore Core { get { return UIScreenStackCore.Shared; } }
        public static bool ClosedThisFrame { get { return LastClosedFrame >= 0 && LastClosedFrame == UnityEngine.Time.frameCount; } }
        public static string TopScreenId { get { return Core.TopEntry != null ? (Core.TopEntry.ScreenId ?? "") : ""; } }
        public static UILayer CurrentLayer { get { return Core.CurrentLayer; } }
        public static IReadOnlyList<IScreen> OpenScreens { get { return Core.OpenScreens; } }
        public static IScreen TopScreen { get { return Core.TopScreen; } }
        public static bool Register(IScreen screen) { return Core.Register(screen); }
        public static bool Unregister(IScreen screen) { return Core.Unregister(screen); }
        public static bool IsTop(IScreen screen) { return Core.IsTop(screen); }
        public static bool Sync(IScreen screen)
        {
            bool changed = Core.Sync(screen);
            NoteTransitions();
            return changed;
        }
        public static void Apply(bool force = false) { }
        public static void ResetForTests()
        {
            Core.Clear();
            _seenCloseCounter = Core.CloseCounter;
            LastClosedFrame = -1;
            UnityEngine.Time.frameCount = 1;
            UnityEngine.Time.timeScale = 1f;
            UnityEngine.Input.Down = null;
        }
        public static void SetClosedThisFrame()
        {
            LastClosedFrame = UnityEngine.Time.frameCount;
        }
        public static void ResetPendingClosed()
        {
            LastClosedFrame = -1;
            _seenCloseCounter = Core.CloseCounter;
        }
        private static void NoteTransitions()
        {
            int c = Core.CloseCounter;
            if (c == _seenCloseCounter) return;
            _seenCloseCounter = c;
            LastClosedFrame = UnityEngine.Time.frameCount;
        }
    }
}
