// Minimal NUnit shim so the EditMode test sources (using NUnit.Framework) compile and run
// under plain dotnet without external packages. Unity Test Runner uses the real NUnit instead.
// Supported: [TestFixture], [Test], [SetUp], [TearDown], [OneTimeSetUp], [OneTimeTearDown] and
// the Assert methods below. NOT supported (leave out of EditMode tests): parameterised tests
// ([TestCase], [TestCaseSource], [Values]), [Test] with arguments, async tests, [Category],
// constraints ([Test] bodies should use Assert.IsTrue/AreEqual/... directly).
using System;
using System.Collections;

namespace NUnit.Framework
{
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = true)]
    public sealed class TestFixtureAttribute : Attribute
    {
    }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
    public sealed class TestAttribute : Attribute
    {
    }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
    public sealed class SetUpAttribute : Attribute
    {
    }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
    public sealed class TearDownAttribute : Attribute
    {
    }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
    public sealed class OneTimeSetUpAttribute : Attribute
    {
    }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
    public sealed class OneTimeTearDownAttribute : Attribute
    {
    }

    public delegate void TestDelegate();

    public class AssertionException : Exception
    {
        public AssertionException(string message) : base(message)
        {
        }
    }

    /// <summary>Thrown by Assert.Pass to end a test successfully, like NUnit's SuccessException.</summary>
    public class SuccessException : Exception
    {
        public SuccessException(string message) : base(message)
        {
        }
    }

    public static class Assert
    {
        public static void Fail(string message = null)
        {
            throw new AssertionException(message ?? "Assert.Fail");
        }

        /// <summary>Ends the test immediately as a PASS (the runner treats SuccessException as success).</summary>
        public static void Pass(string message = null)
        {
            throw new SuccessException(message ?? "Assert.Pass");
        }

        public static void IsTrue(bool condition, string message = null)
        {
            if (!condition) throw new AssertionException(Format("Expected true", condition, message));
        }

        public static void IsFalse(bool condition, string message = null)
        {
            if (condition) throw new AssertionException(Format("Expected false", condition, message));
        }

        public static void IsNull(object anObject, string message = null)
        {
            if (anObject != null) throw new AssertionException(Format("Expected null", anObject, message));
        }

        public static void IsNotNull(object anObject, string message = null)
        {
            if (anObject == null) throw new AssertionException(message ?? "Expected not null, was null");
        }

        public static void AreEqual(int expected, int actual, string message = null)
        {
            if (expected != actual) throw new AssertionException(Format("Expected " + expected + " but was " + actual, actual, message));
        }

        public static void AreEqual(long expected, long actual, string message = null)
        {
            if (expected != actual) throw new AssertionException(Format("Expected " + expected + " but was " + actual, actual, message));
        }

        public static void AreEqual(float expected, float actual, float delta, string message = null)
        {
            if (Math.Abs(expected - actual) > delta) throw new AssertionException(Format("Expected " + expected + " +/- " + delta + " but was " + actual, actual, message));
        }

        public static void AreEqual(double expected, double actual, double delta, string message = null)
        {
            if (Math.Abs(expected - actual) > delta) throw new AssertionException(Format("Expected " + expected + " +/- " + delta + " but was " + actual, actual, message));
        }

        public static void AreEqual(object expected, object actual, string message = null)
        {
            if (!Equals(expected, actual)) throw new AssertionException(Format("Expected " + Show(expected) + " but was " + Show(actual), actual, message));
        }

        public static void AreNotEqual(object expected, object actual, string message = null)
        {
            if (Equals(expected, actual)) throw new AssertionException(Format("Expected something other than " + Show(expected), actual, message));
        }

        public static void Greater(int arg1, int arg2, string message = null)
        {
            if (!(arg1 > arg2)) throw new AssertionException(Format("Expected " + arg1 + " > " + arg2, arg1, message));
        }

        public static void GreaterOrEqual(int arg1, int arg2, string message = null)
        {
            if (!(arg1 >= arg2)) throw new AssertionException(Format("Expected " + arg1 + " >= " + arg2, arg1, message));
        }

        public static void Less(int arg1, int arg2, string message = null)
        {
            if (!(arg1 < arg2)) throw new AssertionException(Format("Expected " + arg1 + " < " + arg2, arg1, message));
        }

        public static void LessOrEqual(int arg1, int arg2, string message = null)
        {
            if (!(arg1 <= arg2)) throw new AssertionException(Format("Expected " + arg1 + " <= " + arg2, arg1, message));
        }

        public static void AreSame(object expected, object actual, string message = null)
        {
            if (!ReferenceEquals(expected, actual)) throw new AssertionException(message ?? "Expected the same instance");
        }

        public static void AreNotSame(object expected, object actual, string message = null)
        {
            if (ReferenceEquals(expected, actual)) throw new AssertionException(message ?? "Expected different instances");
        }

        public static T Throws<T>(TestDelegate code) where T : Exception
        {
            if (code == null) throw new ArgumentNullException(nameof(code));
            try
            {
                code();
            }
            catch (T expected)
            {
                return expected;
            }
            catch (Exception other)
            {
                throw new AssertionException("Expected " + typeof(T).Name + " but got " + other.GetType().Name + ": " + other.Message);
            }
            throw new AssertionException("Expected " + typeof(T).Name + " but no exception was thrown");
        }

        public static void IsEmpty(IEnumerable collection, string message = null)
        {
            if (collection == null) throw new AssertionException(message ?? "Expected empty collection, was null");
            foreach (object item in collection)
            {
                throw new AssertionException(message ?? "Expected empty collection, found an item");
            }
        }

        public static void IsNotEmpty(IEnumerable collection, string message = null)
        {
            if (collection == null) throw new AssertionException(message ?? "Expected non-empty collection, was null");
            foreach (object item in collection)
            {
                return;
            }
            throw new AssertionException(message ?? "Expected non-empty collection, was empty");
        }

        public static void Contains(object expected, ICollection actual, string message = null)
        {
            if (actual == null) throw new AssertionException(message ?? "Expected collection to contain " + Show(expected) + ", was null");
            foreach (object item in actual)
            {
                if (Equals(item, expected)) return;
            }
            throw new AssertionException(message ?? "Expected collection to contain " + Show(expected));
        }

        private static string Format(string core, object actual, string message)
        {
            return string.IsNullOrEmpty(message) ? core : core + " (" + message + ")";
        }

        private static string Show(object value)
        {
            if (value == null) return "null";
            return "'" + value + "'";
        }
    }
}
