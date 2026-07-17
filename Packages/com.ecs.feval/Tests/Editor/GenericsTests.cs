using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Ecs.Feval.Tests
{
    /// <summary>Core-D: generic invocation (explicit nested type args) and structural inference.</summary>
    public sealed class GenericsTests
    {
        private FevalRuntime _runtime;

        public static class Helper
        {
            public static string TypeName<T>() => typeof(T).Name;
            public static T Identity<T>(T value) => value;
            public static T First<T>(IEnumerable<T> items)
            {
                foreach (var item in items) return item;
                return default;
            }
            public static Type PairKey<TKey, TValue>(Dictionary<TKey, TValue> dict) => typeof(TKey);
        }

        [SetUp]
        public void SetUp()
        {
            _runtime = new FevalRuntime(initialUsings: new[]
            {
                "System", "System.Collections.Generic", "Ecs.Feval.Tests",
            });
            _runtime.MainSession.Globals.Declare("nums", new List<int> { 7, 8, 9 }, typeof(List<int>));
            _runtime.MainSession.Globals.Declare("dict", new Dictionary<string, int> { ["k"] = 1 },
                typeof(Dictionary<string, int>));
        }

        private object Eval(string text) => _runtime.Evaluate(text).Value;

        // ---------------------------------------------------------------- explicit type args

        [Test]
        public void ExplicitTypeArgument() =>
            Assert.AreEqual("Int32", Eval("GenericsTests.Helper.TypeName<int>()"));

        [Test]
        public void ExplicitNestedGenericTypeArgument() =>
            Assert.AreEqual("List`1", Eval("GenericsTests.Helper.TypeName<List<int>>()"));

        [Test]
        public void ExplicitArrayTypeArgument() =>
            Assert.AreEqual("Int32[]", Eval("GenericsTests.Helper.TypeName<int[]>()"));

        [Test]
        public void ExplicitTypeArgumentWithValue() =>
            Assert.AreEqual(5L, Eval("GenericsTests.Helper.Identity<long>(5)")); // int widens to long

        // ---------------------------------------------------------------- inference

        [Test]
        public void InferFromArgument() =>
            Assert.AreEqual(42, Eval("GenericsTests.Helper.Identity(42)"));

        [Test]
        public void InferThroughGenericInterface() =>
            Assert.AreEqual(7, Eval("GenericsTests.Helper.First(nums)")); // List<int> → IEnumerable<T>

        [Test]
        public void InferFromArray() =>
            Assert.AreEqual(1, Eval("GenericsTests.Helper.First(new[] { 1, 2 })"));

        [Test]
        public void InferMultipleParameters() =>
            Assert.AreEqual(typeof(string), Eval("GenericsTests.Helper.PairKey(dict)"));

        // ---------------------------------------------------------------- BCL round trips

        [Test]
        public void GenericTypeConstruction()
        {
            Assert.IsInstanceOf<Dictionary<string, List<int>>>(
                Eval("new Dictionary<string, List<int>>()"));
            Assert.AreEqual(0, Eval("new List<List<int>>().Count"));
        }

        [Test]
        public void GenericStaticBclMethod() =>
            Assert.AreEqual(0, Eval("Array.Empty<int>().Length"));

        [Test]
        public void TupleCreate_Inferred()
        {
            Assert.AreEqual("(1, a)", Eval("Tuple.Create(1, \"a\")").ToString());
        }
    }
}
