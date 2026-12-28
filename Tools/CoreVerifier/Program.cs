using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using NUnit.Framework;

namespace Underlord.Core.Verifier
{
    /// <summary>
    /// Reflection test runner: discovers every [TestFixture] / [Test] in this assembly (the
    /// verifier's own JSON-proxy tests plus the EditMode test sources), runs SetUp/Test/TearDown,
    /// prints PASS/FAIL per test and exits non-zero when anything fails. Supports the attribute
    /// set listed in NUnitShim.cs only (no [TestCase]/parameterised/async tests); Assert.Pass()
    /// counts as a pass; a TearDown exception fails the test; SetUp failures fail the test.
    /// Usage: dotnet run --project game/Tools/CoreVerifier [--filter substring]
    /// </summary>
    public static class Program
    {
        public static int Main(string[] args)
        {
            string filter = args != null && args.Length > 0 ? args[0] : null;
            Assembly assembly = typeof(Program).Assembly;
            Console.OutputEncoding = Encoding.UTF8;

            List<Type> fixtures = new List<Type>();
            Type[] allTypes;
            try
            {
                allTypes = assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                allTypes = ex.Types ?? new Type[0];
            }
            for (int i = 0; i < allTypes.Length; i++)
            {
                Type t = allTypes[i];
                if (t == null || !t.IsClass || t.IsAbstract) continue;
                bool isFixture = t.GetCustomAttribute<TestFixtureAttribute>(true) != null;
                bool hasTestMethods = GetMethodsWithAttribute<TestAttribute>(t).Count > 0;
                if (isFixture || hasTestMethods) fixtures.Add(t);
            }
            fixtures.Sort(delegate (Type a, Type b) { return string.CompareOrdinal(a.FullName, b.FullName); });

            int passed = 0;
            int failed = 0;
            List<string> failureLines = new List<string>();

            for (int fi = 0; fi < fixtures.Count; fi++)
            {
                Type fixture = fixtures[fi];
                List<MethodInfo> tests = GetMethodsWithAttribute<TestAttribute>(fixture);
                tests.Sort(delegate (MethodInfo a, MethodInfo b) { return string.CompareOrdinal(a.Name, b.Name); });
                List<MethodInfo> selected = new List<MethodInfo>();
                for (int ti = 0; ti < tests.Count; ti++)
                {
                    string fullName = fixture.Name + "." + tests[ti].Name;
                    if (filter == null || MatchesFilter(filter, fullName)) selected.Add(tests[ti]);
                }
                if (selected.Count == 0) continue;

                object instance = null;
                string fixtureError = null;
                try
                {
                    instance = Activator.CreateInstance(fixture);
                }
                catch (Exception ex)
                {
                    fixtureError = Unwrap(ex).Message;
                }

                if (fixtureError != null)
                {
                    for (int ti = 0; ti < selected.Count; ti++)
                    {
                        failed++;
                        string name = fixture.Name + "." + selected[ti].Name;
                        Console.WriteLine("FAIL " + name + " :: fixture ctor threw: " + fixtureError);
                        failureLines.Add(name);
                    }
                    continue;
                }

                List<MethodInfo> oneTimeSetUp = GetMethodsWithAttribute<OneTimeSetUpAttribute>(fixture);
                List<MethodInfo> setUp = GetMethodsWithAttribute<SetUpAttribute>(fixture);
                List<MethodInfo> tearDown = GetMethodsWithAttribute<TearDownAttribute>(fixture);
                List<MethodInfo> oneTimeTearDown = GetMethodsWithAttribute<OneTimeTearDownAttribute>(fixture);

                try
                {
                    for (int i = 0; i < oneTimeSetUp.Count; i++) Invoke(oneTimeSetUp[i], instance);
                }
                catch (Exception ex)
                {
                    fixtureError = "OneTimeSetUp threw: " + Unwrap(ex).Message;
                }

                for (int ti = 0; ti < selected.Count; ti++)
                {
                    MethodInfo test = selected[ti];
                    string name = fixture.Name + "." + test.Name;
                    if (fixtureError != null)
                    {
                        failed++;
                        Console.WriteLine("FAIL " + name + " :: " + fixtureError);
                        failureLines.Add(name);
                        continue;
                    }
                    bool testPassed = false;
                    string failureText = null;
                    try
                    {
                        for (int i = 0; i < setUp.Count; i++) Invoke(setUp[i], instance);
                        Invoke(test, instance);
                        testPassed = true;
                    }
                    catch (SuccessException)
                    {
                        testPassed = true; // Assert.Pass() ends the test successfully
                    }
                    catch (Exception ex)
                    {
                        Exception inner = Unwrap(ex);
                        failureText = inner.GetType().Name + ": " + inner.Message;
                    }

                    string tearDownError = null;
                    for (int i = 0; i < tearDown.Count; i++)
                    {
                        try
                        {
                            Invoke(tearDown[i], instance);
                        }
                        catch (Exception ex)
                        {
                            Exception inner = Unwrap(ex);
                            tearDownError = inner.GetType().Name + ": " + inner.Message;
                        }
                    }

                    if (testPassed && tearDownError == null)
                    {
                        passed++;
                        Console.WriteLine("PASS " + name);
                    }
                    else
                    {
                        failed++;
                        string why = failureText ?? ("TearDown threw: " + tearDownError);
                        Console.WriteLine("FAIL " + name + " :: " + why);
                        failureLines.Add(name);
                    }
                }

                for (int i = 0; i < oneTimeTearDown.Count; i++)
                {
                    try
                    {
                        Invoke(oneTimeTearDown[i], instance);
                    }
                    catch (Exception)
                    {
                    }
                }
            }

            Console.WriteLine();
            Console.WriteLine("TOTAL " + (passed + failed) + "  PASSED " + passed + "  FAILED " + failed);
            if (failed > 0)
            {
                Console.WriteLine("Failed tests:");
                for (int i = 0; i < failureLines.Count; i++) Console.WriteLine("  - " + failureLines[i]);
                return 1;
            }
            if (passed == 0)
            {
                Console.WriteLine("No tests matched" + (filter != null ? " filter '" + filter + "'" : "") + ".");
                return 2;
            }
            return 0;
        }

        private static List<MethodInfo> GetMethodsWithAttribute<TAttr>(Type type) where TAttr : Attribute
        {
            List<MethodInfo> result = new List<MethodInfo>();
            MethodInfo[] methods = type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.FlattenHierarchy);
            for (int i = 0; i < methods.Length; i++)
            {
                if (methods[i].GetCustomAttribute<TAttr>(true) != null && !methods[i].IsAbstract) result.Add(methods[i]);
            }
            return result;
        }

        private static void Invoke(MethodInfo method, object instance)
        {
            try
            {
                method.Invoke(method.IsStatic ? null : instance, null);
            }
            catch (TargetInvocationException tie)
            {
                if (tie.InnerException != null) throw tie.InnerException;
                throw;
            }
        }

        private static Exception Unwrap(Exception ex)
        {
            while (ex is TargetInvocationException && ex.InnerException != null) ex = ex.InnerException;
            return ex;
        }
        // --filter accepts comma-separated substrings: any match selects the test.
        private static bool MatchesFilter(string filter, string fullName)
        {
            if (string.IsNullOrEmpty(filter)) return true;
            string[] parts = filter.Split(',');
            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i].Trim();
                if (part.Length > 0 && fullName.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }
    }
}
