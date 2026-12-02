using System;

namespace NUnit.Framework
{
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class TestAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Method)]
    public sealed class SetUpAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Method)]
    public sealed class TearDownAttribute : Attribute { }

    public static class Assert
    {
        public static void IsNotNull(object value) { }
        public static void IsTrue(bool condition) { }
        public static void IsTrue(bool condition, string message) { }
        public static void AreEqual(int expected, int actual) { }
        public static void AreEqual(object expected, object actual) { }
        public static void AreSame(object expected, object actual) { }
        public static void AreNotSame(object expected, object actual) { }
        public static T Throws<T>(Action action) where T : Exception => null;
    }
}
