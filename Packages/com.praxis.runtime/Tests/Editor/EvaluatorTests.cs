using System;
using System.Collections.Generic;
using Praxis.Errors;
using NUnit.Framework;

namespace Praxis.Tests
{
    /// <summary>Core-A evaluator coverage: old-Praxis parity plus the first flaw fixes.</summary>
    public sealed class EvaluatorTests
    {
        private PraxisRuntime _runtime;

        // fixture the evaluator reflects against
        public static class Statics
        {
            public static int Counter = 41;
            public static long LongValue = 26124;
            public static string Greet(string name) => "hi " + name;
            public static int Pick(int x) => x;
            public static double Pick(double x) => x + 0.5;
            public static bool TryParse(string s, out int value) => int.TryParse(s, out value);
        }

        public sealed class Instance
        {
            public int Field = 7;
            public string Name { get; set; } = "obj";
            public static string StaticThroughInstance = "static-ok";
            public int this[int i] => i * 2;
            public List<int> Numbers = new List<int> { 10, 20, 30 };
        }

        [SetUp]
        public void SetUp()
        {
            _runtime = new PraxisRuntime(initialUsings: new[] { "System", "System.Collections.Generic" });
            _runtime.MainSession.Globals.Declare("fixture", new Instance(), typeof(Instance));
        }

        private object Eval(string text) => _runtime.Evaluate(text).Value;

        // ---------------------------------------------------------------- literals & arithmetic

        [TestCase("42", 42)]
        [TestCase("1 + 2 * 3", 7)]
        [TestCase("(1 + 2) * 3", 9)]
        [TestCase("10 / 3", 3)]
        [TestCase("10 % 3", 1)]
        [TestCase("-5 + 2", -3)]
        public void IntArithmetic(string text, int expected) => Assert.AreEqual(expected, Eval(text));

        [Test]
        public void DoubleArithmetic() => Assert.AreEqual(2.5, Eval("1 + 1.5"));

        [Test]
        public void MixedPromotion_LongPlusInt() => Assert.AreEqual(3L, Eval("2147483648 + 1 - 2147483646"));

        [Test]
        public void StringConcat() => Assert.AreEqual("ab1", Eval("\"a\" + \"b\" + 1"));

        [Test]
        public void StringConcat_NullIsEmpty()
        {
            // old Praxis: ArgumentNullException — real C# treats null as ""
            Assert.AreEqual("a", Eval("\"a\" + null"));
            Assert.AreEqual("b", Eval("null + \"b\""));
        }

        // ---------------------------------------------------------------- variables & statements

        [Test]
        public void VarDeclarationAndUse() => Assert.AreEqual(3, Eval("var a = 1; a + 2"));

        [Test]
        public void VarPersistsAcrossEvaluations()
        {
            Eval("var counter = 10");
            Assert.AreEqual(11, Eval("counter + 1"));
        }

        [Test]
        public void AnsHoldsLastResult()
        {
            Eval("40 + 1");
            Assert.AreEqual(42, Eval("ans + 1"));
        }

        [Test]
        public void VarWithNull_ThenMemberAccessGivesClearError()
        {
            Eval("var nothing = null");
            var ex = Assert.Throws<PraxisRuntimeException>(() => Eval("nothing.Length"));
            Assert.AreEqual(ErrorCodes.NullReference, ex.Code);
        }

        [Test]
        public void TypedDeclaration() => Assert.AreEqual(5, Eval("int five = 5; five"));

        [Test]
        public void CompoundAssignment() => Assert.AreEqual(15, Eval("var x = 10; x += 5; x"));

        [Test]
        public void IncrementDecrement()
        {
            Assert.AreEqual(6, Eval("var i = 5; ++i"));
            Assert.AreEqual(6, Eval("var j = 6; j++")); // post returns old value
            Assert.AreEqual(7, Eval("j"));
        }

        // ---------------------------------------------------------------- static & instance members

        [Test]
        public void StaticProperty_FullyQualified() =>
            Assert.IsInstanceOf<DateTime>(Eval("System.DateTime.Now"));

        [Test]
        public void StaticViaUsings() => Assert.IsInstanceOf<DateTime>(Eval("DateTime.Now"));

        [Test]
        public void PredefinedTypeStatics() => Assert.AreEqual(int.MaxValue, Eval("int.MaxValue"));

        [Test]
        public void StaticMethodCall() => Assert.AreEqual(4, Eval("Math.Max(4, 2)"));

        [Test]
        public void StaticFieldReadAndFixtureAccess()
        {
            Assert.AreEqual(41, Eval("Praxis.Tests.EvaluatorTests.Statics.Counter"));
            Assert.AreEqual(7, Eval("fixture.Field"));
            Assert.AreEqual("obj", Eval("fixture.Name"));
        }

        [Test]
        public void StaticMemberThroughInstanceChain()
        {
            // common interpreter pitfall: Instance XOR Static binding flags
            Assert.AreEqual("static-ok", Eval("fixture.StaticThroughInstance"));
        }

        [Test]
        public void InstanceMethodCall() => Assert.AreEqual("HI", Eval("\"hi\".ToUpper()"));

        [Test]
        public void MethodChaining() => Assert.AreEqual("i", Eval("\"hi\".ToUpper().ToLower().Substring(1)"));

        [Test]
        public void NumericArgumentWidening()
        {
            // common interpreter pitfall: no implicit widening in calls
            Assert.AreEqual(true, Eval("Praxis.Tests.EvaluatorTests.Statics.LongValue.Equals(26124L)"));
            Assert.AreEqual(4.0, Eval("Math.Sqrt(16)")); // int → double
        }

        [Test]
        public void OverloadPrefersExactMatch()
        {
            Assert.AreEqual(3, Eval("Praxis.Tests.EvaluatorTests.Statics.Pick(3)"));
            Assert.AreEqual(4.0, Eval("Praxis.Tests.EvaluatorTests.Statics.Pick(3.5)"));
        }

        [Test]
        public void OutVarArgument()
        {
            Assert.AreEqual(true, Eval("int.TryParse(\"42\", out var parsed)"));
            Assert.AreEqual(42, Eval("parsed"));
        }

        // ---------------------------------------------------------------- indexing & misc

        [Test]
        public void ArrayAndListIndexGet()
        {
            Eval("var list = new List<int>()");
            Eval("list.Add(5)");
            Assert.AreEqual(5, Eval("list[0]"));
            Assert.AreEqual(20, Eval("fixture.Numbers[1]"));
        }

        [Test]
        public void StringIndexer() => Assert.AreEqual('b', Eval("\"abc\"[1]"));

        [Test]
        public void CustomIndexer() => Assert.AreEqual(6, Eval("fixture[3]"));

        [Test]
        public void NullConditional_Member()
        {
            Eval("var missing = null");
            Assert.IsNull(Eval("missing?.ToString()"));
        }

        [Test]
        public void TypeOf() => Assert.AreEqual(typeof(List<int>), Eval("typeof(List<int>)"));

        [Test]
        public void NewObject() =>
            Assert.AreEqual("ok", Eval("new System.Text.StringBuilder(\"ok\").ToString()"));

        [Test]
        public void InterpolatedString()
        {
            Assert.AreEqual("v=42!", Eval("var v = 42; $\"v={v}!\""));
            Assert.AreEqual("pi=3.14", Eval("$\"pi={Math.PI:F2}\""));
            Assert.AreEqual("x=   42", Eval("var n = 42; $\"x={n,5}\""));
        }

        [Test]
        public void UsingDirectiveEnablesShortNames()
        {
            var runtime = new PraxisRuntime(initialUsings: new[] { "System" });
            Assert.Throws<PraxisBindException>(() => runtime.Evaluate("new List<int>()"));
            runtime.Evaluate("using System.Collections.Generic");
            Assert.IsInstanceOf<List<int>>(runtime.Evaluate("new List<int>()").Value);
        }

        [Test]
        public void VoidCall_HasNoValue()
        {
            var result = _runtime.Evaluate("Console.Out.Flush()");
            Assert.IsFalse(result.HasValue);
        }

        [Test]
        public void Dump_FormatsCollections() =>
            StringAssert.Contains("[10, 20, 30]", (string)Eval("`fixture.Numbers"));

        // ---------------------------------------------------------------- error quality

        [Test]
        public void UnknownMember_SuggestsDidYouMean()
        {
            var ex = Assert.Throws<PraxisBindException>(() => Eval("\"s\".lenght"));
            StringAssert.Contains("Length", ex.Message);
        }

        [Test]
        public void MethodUsedAsValue_ClearMessage()
        {
            var ex = Assert.Throws<PraxisBindException>(() => Eval("\"s\".ToUpper"));
            Assert.AreEqual(ErrorCodes.MethodUsedAsValue, ex.Code);
            StringAssert.Contains("ToUpper(...)", ex.Message);
        }

        [Test]
        public void NoOverload_ListsCandidates()
        {
            var ex = Assert.Throws<PraxisBindException>(() => Eval("Math.Max(\"a\", \"b\")"));
            Assert.AreEqual(ErrorCodes.NoOverloadMatches, ex.Code);
            StringAssert.Contains("Max(", ex.Message);
        }

        [Test]
        public void UnknownIdentifier_MentionsUsings()
        {
            var ex = Assert.Throws<PraxisBindException>(() => Eval("garbage123"));
            Assert.AreEqual(ErrorCodes.UnknownIdentifier, ex.Code);
            StringAssert.Contains("usings", ex.Message);
        }

        [Test]
        public void ExceptionInsideCall_SurfacesInnerType()
        {
            var ex = Assert.Throws<PraxisRuntimeException>(() => Eval("int.Parse(\"nope\")"));
            StringAssert.Contains("FormatException", ex.Message);
        }
    }
}
