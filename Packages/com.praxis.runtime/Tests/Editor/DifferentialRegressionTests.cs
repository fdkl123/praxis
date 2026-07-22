using System.Collections.Generic;
using NUnit.Framework;

namespace Praxis.Tests
{
    /// <summary>
    /// Regressions surfaced by the Roslyn differential harness (Tools/Praxis.DiffTest) and fixed
    /// in-core. The harness needs Roslyn and isn't part of the Unity test run, so each divergence
    /// it found is pinned here against the same expected value C# produces.
    /// </summary>
    public sealed class DifferentialRegressionTests
    {
        private PraxisRuntime _runtime;

        [SetUp]
        public void SetUp() => _runtime = new PraxisRuntime(initialUsings: new[]
        {
            "System", "System.Linq", "System.Collections.Generic",
        });

        private object Eval(string text) => _runtime.Evaluate(text).Value;

        // ---- nullable GetValueOrDefault (a boxed nullable erases to its underlying type;
        //      a null one has no receiver, yet the call is still legal)
        [Test]
        public void NullableGetValueOrDefault_OnValue()
        {
            Assert.AreEqual(5, Eval("((int?)5).GetValueOrDefault()"));
            Assert.AreEqual(5, Eval("((int?)5).GetValueOrDefault(9)"));
        }

        [Test]
        public void NullableGetValueOrDefault_OnNull()
        {
            Assert.AreEqual(0, Eval("((int?)null).GetValueOrDefault()"));
            Assert.AreEqual(9, Eval("((int?)null).GetValueOrDefault(9)"));
        }

        // ---- lambda return-type inference for the indexed Select overload Func<T,int,TResult>
        [Test]
        public void IndexedSelect_InfersElementType()
        {
            Assert.AreEqual(9, Eval("new[] { 1, 2, 3 }.Select((x, i) => x + i).Sum()"));
        }

        // ---- SelectMany's collection selector Func<T,IEnumerable<TResult>>: the target sits
        //      inside the return type and must be recovered from the sampled result
        [Test]
        public void SelectMany_InfersElementType()
        {
            Assert.AreEqual(4, Eval("new[] { \"ab\", \"cd\" }.SelectMany(s => s).Count()"));
        }

        // ---- overload "better function member": int→long beats int→double (long→double exists)
        [Test]
        public void OverloadBetterness_PrefersNarrowerNumericTarget()
        {
            // TimeSpan.FromMinutes has (long) and (double) overloads in .NET; an int arg must
            // pick (long) → 90 minutes = 1.5 hours, not stay ambiguous.
            Assert.AreEqual(1.5, Eval("System.TimeSpan.FromMinutes(90).TotalHours"));
        }

        [Test]
        public void OverloadBetterness_StringBuilderAppendCharCount()
        {
            Assert.AreEqual("xxx", Eval(
                "var sb = new System.Text.StringBuilder(); sb.Append('x', 3); sb.ToString()"));
        }

        // ---- dictionary / multi-arg collection initializer `{ { k, v } }` → Add(k, v)
        [Test]
        public void DictionaryCollectionInitializer()
        {
            Assert.AreEqual(true, Eval(
                "var d = new Dictionary<string, int> { { \"x\", 10 } }; d.ContainsKey(\"x\")"));
            Assert.AreEqual(30, Eval(
                "var d = new Dictionary<string, int> { { \"a\", 10 }, { \"b\", 20 } }; d[\"a\"] + d[\"b\"]"));
        }

        // ---- selector Sum/Max bind to the type the selector actually returns (int, not decimal)
        [Test]
        public void SelectorAggregate_UsesLambdaReturnType()
        {
            Assert.AreEqual(30, Eval("new[] { 1, 2, 3, 4 }.Sum(x => x * x)"));
            Assert.AreEqual(6, Eval("new[] { 1, 2, 3 }.Max(x => x * 2)"));
            Assert.IsInstanceOf<int>(Eval("new[] { 1, 2, 3, 4 }.Sum(x => x * x)"));
        }

        // ---- Zip's two-source selector Func<TFirst,TSecond,TResult> infers TResult
        [Test]
        public void Zip_InfersResultType()
        {
            Assert.AreEqual(66, Eval(
                "new[] { 1, 2, 3 }.Zip(new[] { 10, 20, 30 }, (a, b) => a + b).Sum()"));
        }

        // ---- lifted nullable operators: null propagates (arithmetic), relational is false
        [Test]
        public void NullableLiftedOperators()
        {
            Assert.AreEqual(null, Eval("(int?)null + 5"));
            Assert.AreEqual(8, Eval("(int?)5 + (int?)3"));
            Assert.AreEqual(false, Eval("(int?)null < 5"));
        }

        // ---- string literals are interned, matching C#
        [Test]
        public void StringLiteralsAreInterned()
        {
            Assert.AreEqual(true, Eval("object.ReferenceEquals(\"a\", \"a\")"));
        }

        // ---- params-array expansion
        [Test]
        public void ParamsExpansion()
        {
            Assert.AreEqual("1234", Eval("string.Format(\"{0}{1}{2}{3}\", 1, 2, 3, 4)"));
            Assert.AreEqual("abcd", Eval("string.Concat(\"a\", \"b\", \"c\", \"d\")"));
        }
    }
}
