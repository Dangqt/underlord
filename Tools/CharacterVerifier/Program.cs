using System;
using System.Collections.Generic;
using System.Reflection;

namespace Underlord.CharacterVerifier
{
    /// <summary>Marks a public/private static or instance method with no parameters as a test.</summary>
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class TestAttribute : Attribute
    {
    }

    public sealed class CheckFailedException : Exception
    {
        public CheckFailedException(string message) : base(message)
        {
        }
    }

    /// <summary>Tiny assert helper (NUnit-free).</summary>
    public static class Check
    {
        public static void True(bool condition, string message)
        {
            if (!condition) throw new CheckFailedException(message);
        }

        public static void False(bool condition, string message)
        {
            if (condition) throw new CheckFailedException(message);
        }

        public static void Equal<T>(T expected, T actual, string message)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
            {
                throw new CheckFailedException(message + " (expected " + expected + ", got " + actual + ")");
            }
        }

        public static void NotEqual<T>(T notExpected, T actual, string message)
        {
            if (EqualityComparer<T>.Default.Equals(notExpected, actual))
            {
                throw new CheckFailedException(message + " (both " + actual + ")");
            }
        }

        public static void NotNull(object value, string message)
        {
            if (value == null) throw new CheckFailedException(message + " (null)");
        }

        public static void InRange(float value, float min, float max, string message)
        {
            if (float.IsNaN(value) || value < min || value > max)
            {
                throw new CheckFailedException(message + " (value " + value.ToString("0.#####", System.Globalization.CultureInfo.InvariantCulture) + " outside [" + min + ", " + max + "])");
            }
        }

        public static void Fail(string message)
        {
            throw new CheckFailedException(message);
        }
    }

    /// <summary>
    /// Reflection runner: runs every [Test] method, prints PASS/FAIL per test and a TOTAL line.
    /// Exit codes: 0 all passed, 1 failures, 2 no tests matched. Optional arg: name filter.
    /// </summary>
    public static class Program
    {
        public static int Main(string[] args)
        {
            string filter = args != null && args.Length > 0 ? args[0] : null;
            Assembly assembly = typeof(Program).Assembly;
            Type[] allTypes;
            try
            {
                allTypes = assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                allTypes = ex.Types;
            }

            List<MethodInfo> tests = new List<MethodInfo>();
            for (int i = 0; i < allTypes.Length; i++)
            {
                Type t = allTypes[i];
                if (t == null || !t.IsClass || t.IsAbstract) continue;
                MethodInfo[] methods = t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly);
                for (int m = 0; m < methods.Length; m++)
                {
                    MethodInfo method = methods[m];
                    if (method.GetCustomAttribute<TestAttribute>(true) == null) continue;
                    if (method.GetParameters().Length != 0) continue;
                    string fullName = t.Name + "." + method.Name;
                    if (filter != null && fullName.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    tests.Add(method);
                }
            }
            tests.Sort(delegate (MethodInfo a, MethodInfo b)
            {
                return string.CompareOrdinal(a.DeclaringType.Name + "." + a.Name, b.DeclaringType.Name + "." + b.Name);
            });

            int passed = 0;
            int failed = 0;
            for (int i = 0; i < tests.Count; i++)
            {
                MethodInfo method = tests[i];
                string name = method.DeclaringType.Name + "." + method.Name;
                try
                {
                    object instance = method.IsStatic ? null : Activator.CreateInstance(method.DeclaringType);
                    method.Invoke(instance, null);
                    passed++;
                    Console.WriteLine("PASS " + name);
                }
                catch (TargetInvocationException tie)
                {
                    Exception inner = tie.InnerException ?? tie;
                    failed++;
                    Console.WriteLine("FAIL " + name + " :: " + inner.GetType().Name + ": " + inner.Message);
                }
                catch (Exception ex)
                {
                    failed++;
                    Console.WriteLine("FAIL " + name + " :: " + ex.GetType().Name + ": " + ex.Message);
                }
            }

            Console.WriteLine();
            Console.WriteLine("TOTAL " + (passed + failed) + "  PASSED " + passed + "  FAILED " + failed);
            if (failed > 0) return 1;
            if (passed == 0) return 2;
            return 0;
        }
    }
}
