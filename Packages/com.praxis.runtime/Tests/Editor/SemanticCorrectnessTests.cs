using System;
using System.Collections.Generic;
using Praxis.Errors;
using NUnit.Framework;

namespace Praxis.Tests
{
    /// <summary>
    /// Acceptance suite pinning Praxis to real C# semantics — each region guards against a
    /// pitfall that naive reflection-based interpreters commonly get wrong (dropped
    /// comparison operators, silent indexer-assignment no-ops, struct write-back, numeric
    /// widening in overload resolution, etc.).
    /// </summary>
    public sealed class SemanticCorrectnessTests
    {
        private PraxisRuntime _runtime;

        public sealed class Fixture
        {
            public long LongField = 26124;
            public float FloatField = 1.5f;
            public int[] Numbers = { 1, 2, 3 };
            public Dictionary<string, int> Map = new Dictionary<string, int> { ["a"] = 1 };
            public static string StaticName = "static";
            public Inner Nested = new Inner();

            public struct Inner
            {
                public float x;
                public float y;
            }

            public Inner NestedProp { get; set; }
        }

        [SetUp]
        public void SetUp()
        {
            _runtime = new PraxisRuntime(initialUsings: new[] { "System", "System.Collections.Generic" });
            _runtime.MainSession.Globals.Declare("f", new Fixture(), typeof(Fixture));
        }

        private object Eval(string text) => _runtime.Evaluate(text).Value;

        // #1 — old: '==' silently dropped, `1 == 2` returned 1 (the LHS)
        [Test]
        public void Flaw01_ComparisonOperators()
        {
            Assert.AreEqual(false, Eval("1 == 2"));
            Assert.AreEqual(true, Eval("1 != 2"));
            Assert.AreEqual(true, Eval("1 < 2"));
            Assert.AreEqual(false, Eval("1 > 2"));
            Assert.AreEqual(true, Eval("2 <= 2"));
            Assert.AreEqual(true, Eval("3 >= 2"));
            Assert.AreEqual(true, Eval("\"a\" == \"a\""));
            Assert.AreEqual(true, Eval("1 == 1.0"));            // cross-type numeric
            Assert.AreEqual(true, Eval("f.LongField == 26124")); // long vs int literal
            Assert.AreEqual(true, Eval("null == null"));
            Assert.AreEqual(false, Eval("\"x\" == null"));
        }

        // #2 — old: no parentheses grouping
        [Test]
        public void Flaw02_ParenthesesGrouping()
        {
            Assert.AreEqual(9, Eval("(1 + 2) * 3"));
            Assert.AreEqual(2.0, Eval("(1 + 3) / 2.0"));
        }

        // #3 — old: no && || ! (only |)
        [Test]
        public void Flaw03_LogicalOperators()
        {
            Assert.AreEqual(false, Eval("!true"));
            Assert.AreEqual(true, Eval("true && true"));
            Assert.AreEqual(true, Eval("false || true"));
        }

        [Test]
        public void Flaw03b_ShortCircuit_RhsNotEvaluated()
        {
            // int.Parse("boom") would throw — short circuit must prevent it
            Assert.AreEqual(false, Eval("false && int.Parse(\"boom\") == 1"));
            Assert.AreEqual(true, Eval("true || int.Parse(\"boom\") == 1"));
        }

        // #4 — old: no ternary, ??, ?.
        [Test]
        public void Flaw04_TernaryCoalesceNullConditional()
        {
            Assert.AreEqual("yes", Eval("1 < 2 ? \"yes\" : \"no\""));
            Assert.AreEqual("fallback", Eval("null ?? \"fallback\""));
            Assert.AreEqual("value", Eval("\"value\" ?? \"fallback\""));
            Assert.IsNull(Eval("var nothing = null; nothing?.ToString()"));
            Assert.AreEqual(5, Eval("\"hello\"?.Length"));
        }

        // #5 — old: no C-style casts
        [Test]
        public void Flaw05_Casts()
        {
            Assert.AreEqual(3, Eval("(int)3.9"));            // truncation, not rounding
            Assert.AreEqual((byte)44, Eval("(byte)300"));    // unchecked wrap
            Assert.AreEqual(1L, Eval("(long)1"));
            Assert.AreEqual(typeof(long), _runtime.Evaluate("(long)1").Type);
            Assert.AreEqual(65, Eval("(int)'A'"));
            Assert.AreEqual('A', Eval("(char)65"));
        }

        // #6 — old: arr[0]=v and dict[k]=v were silent no-ops
        [Test]
        public void Flaw06_IndexerAssignment()
        {
            Assert.AreEqual(99, Eval("f.Numbers[0] = 99; f.Numbers[0]"));
            Assert.AreEqual(42, Eval("f.Map[\"a\"] = 42; f.Map[\"a\"]"));
            Assert.AreEqual(7, Eval("f.Map[\"new\"] = 7; f.Map[\"new\"]")); // add via indexer
            Assert.AreEqual(100, Eval("var list = new List<int>(); list.Add(1); list[0] = 100; list[0]"));
        }

        // #7 — old: statics unreachable through instance chains (Instance XOR Static)
        [Test]
        public void Flaw07_StaticThroughInstance()
        {
            Assert.AreEqual("static", Eval("f.StaticName"));
        }

        // #8 — old: "a" + null threw ArgumentNullException
        [Test]
        public void Flaw08_NullSafeConcat()
        {
            Assert.AreEqual("a", Eval("\"a\" + null"));
            Assert.AreEqual("x1", Eval("var s = null; \"x\" + s + 1"));
        }

        // #9 — old: longField.Equals(26124) silently false (no numeric widening)
        [Test]
        public void Flaw09_NumericWideningInCalls()
        {
            Assert.AreEqual(true, Eval("f.LongField.Equals(26124L)"));
            Assert.AreEqual(true, Eval("f.LongField == 26124"));
            Assert.AreEqual(4.0, Eval("Math.Sqrt(16)")); // int literal → double param
        }

        // #10 — old: obj.Method (no parens) → cryptic "Member not found"
        [Test]
        public void Flaw10_MethodAsValue_ClearError()
        {
            var ex = Assert.Throws<PraxisBindException>(() => Eval("\"s\".ToUpper"));
            Assert.AreEqual(ErrorCodes.MethodUsedAsValue, ex.Code);
        }

        // #11 — old: silent failures everywhere; now: positioned hard errors
        [Test]
        public void Flaw11_TrailingTokens_HardError()
        {
            var ex = Assert.Throws<PraxisParseException>(() => Eval("1 2"));
            Assert.AreEqual(ErrorCodes.TrailingTokens, ex.Code);
            Assert.AreEqual(2, ex.Span.Start);
        }

        // literal typing — old: 1.5 was float; C#: double
        [Test]
        public void LiteralTyping()
        {
            Assert.AreEqual(typeof(double), _runtime.Evaluate("1.5").Type);
            Assert.AreEqual(typeof(float), _runtime.Evaluate("1.5f").Type);
            Assert.AreEqual(typeof(decimal), _runtime.Evaluate("1.5m").Type);
        }

        // struct write-back — old: struct member assignment silently useless
        [Test]
        public void StructWriteBack_FieldChain()
        {
            Assert.AreEqual(5f, Eval("f.Nested.x = 5; f.Nested.x"));
        }

        [Test]
        public void StructWriteBack_PropertyChain()
        {
            Assert.AreEqual(9f, Eval("f.NestedProp.y = 9; f.NestedProp.y"));
        }

        // bitwise & shifts — old: only '|'
        [Test]
        public void BitwiseAndShifts()
        {
            Assert.AreEqual(4, Eval("6 & 12"));
            Assert.AreEqual(14, Eval("6 | 12"));
            Assert.AreEqual(10, Eval("6 ^ 12"));
            Assert.AreEqual(-7, Eval("~6"));
            Assert.AreEqual(24, Eval("3 << 3"));
            Assert.AreEqual(2, Eval("17 >> 3"));
            Assert.AreEqual(20, Eval("var b = 5; b <<= 2; b"));
        }

        // enum flags via bitwise
        [Test]
        public void EnumFlags()
        {
            Assert.AreEqual(StringSplitOptions.RemoveEmptyEntries,
                Eval("StringSplitOptions.RemoveEmptyEntries & (StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.None)"));
            Assert.AreEqual(true, Eval("StringSplitOptions.None == StringSplitOptions.None"));
        }

        // is / as / typeof / default
        [Test]
        public void TypeTestingOperators()
        {
            Assert.AreEqual(true, Eval("\"s\" is string"));
            Assert.AreEqual(false, Eval("1 is string"));
            Assert.AreEqual(true, Eval("f.Numbers is System.Collections.IEnumerable"));
            Assert.AreEqual("s", Eval("\"s\" as string"));
            Assert.IsNull(Eval("(object)1 as string"));
            Assert.AreEqual(3, Eval("(object)\"abc\" is string text ? text.Length : 0"));
            Assert.AreEqual(0, Eval("default(int)"));
            Assert.IsNull(Eval("default(string)"));
            Assert.AreEqual("Numbers", Eval("nameof(f.Numbers)"));
        }

        // array creation
        [Test]
        public void ArrayCreation()
        {
            Assert.AreEqual(3, Eval("new int[3].Length"));
            Assert.AreEqual(2, Eval("new int[] { 1, 2 }[1]"));
            Assert.AreEqual(2, Eval("new[] { 1, 2 }[1]"));
            Assert.AreEqual(typeof(double[]), _runtime.Evaluate("new[] { 1.0, 2.0 }").Type);
            Assert.AreEqual(5, Eval("new int[2] { 4, 5 }[1]"));
        }

        // ------------------------------------------------------------ control flow (Core-C)

        [Test]
        public void ControlFlow_IfElse()
        {
            Assert.AreEqual("big", Eval("var v = 10; if (v > 5) \"big\"; else \"small\""));
            Assert.AreEqual("small", Eval("var w = 1; if (w > 5) { \"big\"; } else { \"small\"; }"));
        }

        [Test]
        public void ControlFlow_ForLoop()
        {
            Assert.AreEqual(45, Eval("var sum = 0; for (var i = 0; i < 10; i++) { sum += i; } sum"));
        }

        [Test]
        public void ControlFlow_While()
        {
            Assert.AreEqual(8, Eval("var n = 1; while (n < 5) n *= 2; n"));
        }

        [Test]
        public void ControlFlow_Foreach()
        {
            Assert.AreEqual(6, Eval("var total = 0; foreach (var x in f.Numbers) total += x; total"));
        }

        [Test]
        public void ControlFlow_BreakContinue()
        {
            // increments at i = 0, 2, 3 (i=1 continues, i=4 breaks)
            Assert.AreEqual(3, Eval("var c = 0; for (var i = 0; i < 10; i++) { if (i == 4) break; if (i == 1) continue; c++; } c"));
        }

        [Test]
        public void ControlFlow_BlockScoping()
        {
            // block-local declarations don't leak
            Eval("if (true) { var blockLocal = 1; }");
            Assert.Throws<PraxisBindException>(() => Eval("blockLocal"));
            // but outer variables are writable from inside
            Assert.AreEqual(2, Eval("var outer = 1; if (true) { outer = 2; } outer"));
        }

        [Test]
        public void ControlFlow_IterationLimit()
        {
            var ex = Assert.Throws<PraxisRuntimeException>(() => Eval("while (true) { }"));
            Assert.AreEqual(ErrorCodes.IterationLimitExceeded, ex.Code);
        }

        [Test]
        public void ControlFlow_NestedLoops()
        {
            Assert.AreEqual(100, Eval(
                "var acc = 0; for (var i = 0; i < 10; i++) { for (var j = 0; j < 10; j++) { acc++; } } acc"));
        }
    }
}
