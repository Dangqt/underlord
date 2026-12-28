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

    public class Object
    {
        public string name = "";
        /// <summary>Scene registry: everything Register()'d is returned by FindObjectsByType / FindAnyObjectByType.</summary>
        public static readonly List<Object> SceneObjects = new List<Object>();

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
    }

    public class GameObject : Object
    {
        public bool activeSelf = true;
        public Transform transform;

        public GameObject(string name = "")
        {
            this.name = name ?? "";
            transform = new Transform();
            transform.owner = this;
        }

        public void SetActive(bool value)
        {
            activeSelf = value;
        }
    }

    public class Transform : Component
    {
    }

    public class Component : Object
    {
        internal GameObject owner;

        public GameObject gameObject { get { return owner; } }
        public Transform transform { get { return owner != null ? owner.transform : null; } }
    }

    public class Behaviour : Component
    {
        public bool enabled = true;
        public bool isActiveAndEnabled { get { return enabled && owner != null && owner.activeSelf; } }
    }

    public class MonoBehaviour : Behaviour
    {
    }

    public class Collider : Component
    {
    }

    public class BoxCollider : Collider
    {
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
