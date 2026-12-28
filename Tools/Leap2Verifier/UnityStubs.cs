// HAND-WRITTEN STUBS — HARNESS ONLY (Leap2Verifier). These are NOT Unity: they model only the
// tiny UnityEngine surface the Leap 2 interactables touch (attributes, MonoBehaviour base,
// BoxCollider for [RequireComponent], Debug). Real Unity behaviour (serialization, collider
// raycasts, PlayerInteractor, scene wiring, minigame state) is UNVERIFIED by this harness.
using System;
using System.Collections.Generic;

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

    public enum FindObjectsInactive
    {
        Exclude = 0,
        Include = 1
    }

    public class Object
    {
        /// <summary>Harness stub (no scene): nothing is ever found, so duck-typed reflection hooks fall through to the legacy path.</summary>
        public static T[] FindObjectsByType<T>(FindObjectsInactive inactive) where T : Object
        {
            return new T[0];
        }
    }

    public class Component : Object
    {
    }

    public class Behaviour : Component
    {
        public bool enabled = true;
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

        public static void Clear()
        {
            Warnings.Clear();
            Errors.Clear();
        }
    }
}
