using System;
using System.Collections.Generic;
using System.Text;

namespace Underlord.Leap2Verifier
{
    /// <summary>Tiny assert helper (NUnit-free, like Tools/CharacterVerifier).</summary>
    public static class Check
    {
        public static void True(bool condition, string message)
        {
            if (!condition) throw new Exception("expected true: " + message);
        }

        public static void False(bool condition, string message)
        {
            if (condition) throw new Exception("expected false: " + message);
        }

        public static void Equal<T>(T expected, T actual, string message)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                throw new Exception(message + " -- expected <" + expected + "> got <" + actual + ">");
        }

        public static void Near(float expected, float actual, float eps, string message)
        {
            if (float.IsNaN(actual) || Math.Abs(expected - actual) > eps)
                throw new Exception(message + " -- expected ~" + expected.ToString("0.####") + " got " + actual.ToString("0.####"));
        }

        public static void NotNull(object o, string message)
        {
            if (o == null) throw new Exception("expected non-null: " + message);
        }

        public static void Throws<T>(Action action, string message) where T : Exception
        {
            try { action(); }
            catch (T) { return; }
            catch (Exception ex) { throw new Exception(message + " -- wrong exception " + ex.GetType().Name + ": " + ex.Message); }
            throw new Exception(message + " -- expected " + typeof(T).Name);
        }

        public static void Seq<T>(IList<T> expected, IList<T> actual, string message)
        {
            if (expected.Count != actual.Count)
                throw new Exception(message + " -- count expected " + expected.Count + " got " + actual.Count + " [" + string.Join(" | ", actual) + "]");
            for (int i = 0; i < expected.Count; i++)
            {
                if (!EqualityComparer<T>.Default.Equals(expected[i], actual[i]))
                    throw new Exception(message + " -- at " + i + " expected <" + expected[i] + "> got <" + actual[i] + ">");
            }
        }
    }

    /// <summary>
    /// Leap 2 (L5-L7) runtime-interactable verifier: runs the tests listed in <see cref="Tests.All"/>
    /// against the REAL engine-free Core sources (compiled in this project) and the REAL Leap 2
    /// gameplay sources with UnityEngine + MinigameDirector stubbed. Usage:
    ///   dotnet run --project game/Tools/Leap2Verifier [--filter substring]
    /// Exit code 0 when every selected test passes.
    /// </summary>
    public static class Program
    {
        public static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            string filter = args != null && args.Length > 0 ? args[0] : null;
            List<KeyValuePair<string, Action>> tests = Tests.All();
            int passed = 0;
            int failed = 0;
            List<string> failures = new List<string>();
            for (int i = 0; i < tests.Count; i++)
            {
                string name = tests[i].Key;
                if (filter != null && name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                Tests.Setup();
                try
                {
                    tests[i].Value();
                    passed++;
                    Console.WriteLine("PASS  " + name);
                }
                catch (Exception ex)
                {
                    failed++;
                    string line = name + " :: " + ex.GetType().Name + ": " + ex.Message;
                    Console.WriteLine("FAIL  " + line);
                    failures.Add(line);
                }
                finally
                {
                    Tests.Teardown();
                }
            }
            Console.WriteLine();
            Console.WriteLine("TOTAL " + (passed + failed) + " PASSED " + passed + " FAILED " + failed);
            if (failed > 0)
            {
                Console.WriteLine("FAILURES:");
                for (int i = 0; i < failures.Count; i++) Console.WriteLine("  - " + failures[i]);
                return 1;
            }
            return 0;
        }
    }
}
