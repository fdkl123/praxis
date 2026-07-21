using Praxis.Errors;
using NUnit.Framework;
using static Praxis.Tests.SyntaxTestHelpers;

namespace Praxis.Tests
{
    public sealed class ParserTests
    {
        // ---------------------------------------------------------------- precedence

        [TestCase("1 + 2 * 3", "(+ 1 (* 2 3))")]
        [TestCase("(1 + 2) * 3", "(* (+ 1 2) 3)")]
        [TestCase("1 - 2 - 3", "(- (- 1 2) 3)")]
        [TestCase("1 + 2 < 3 * 4", "(< (+ 1 2) (* 3 4))")]
        [TestCase("a == b != c", "(!= (== a b) c)")]
        [TestCase("a && b || c && d", "(|| (&& a b) (&& c d))")]
        [TestCase("a | b ^ c & d", "(| a (^ b (& c d)))")]
        [TestCase("a == b && c == d", "(&& (== a b) (== c d))")]
        [TestCase("1 << 2 + 3", "(<< 1 (+ 2 3))")]
        [TestCase("a >> 2", "(>> a 2)")]
        [TestCase("a ?? b ?? c", "(?? a (?? b c))")]
        [TestCase("a ?? b || c", "(?? a (|| b c))")]
        [TestCase("!a && b", "(&& (! a) b)")]
        [TestCase("-a * b", "(* (u- a) b)")]
        [TestCase("~a | b", "(| (~ a) b)")]
        public void Precedence(string text, string expected) =>
            Assert.AreEqual(expected, ParseToSExpr(text));

        [TestCase("a ? b : c", "(?: a b c)")]
        [TestCase("a ? b : c ? d : e", "(?: a b (?: c d e))")]
        [TestCase("a == 1 ? b + 1 : c * 2", "(?: (== a 1) (+ b 1) (* c 2))")]
        public void Ternary(string text, string expected) =>
            Assert.AreEqual(expected, ParseToSExpr(text));

        // ---------------------------------------------------------------- postfix

        [TestCase("a.b.c", "(. (. a b) c)")]
        [TestCase("a?.b", "(?. a b)")]
        [TestCase("a.b()", "(call (. a b))")]
        [TestCase("f(1, 2)", "(call f 1 2)")]
        [TestCase("a[0]", "(index a 0)")]
        [TestCase("a?[0]", "(?index a 0)")]
        [TestCase("a.b[0].c(d)", "(call (. (index (. a b) 0) c) d)")]
        [TestCase("int.Parse(s)", "(call (. Int32 Parse) s)")]
        [TestCase("f(out x)", "(call f (out x))")]
        [TestCase("f(out var x)", "(call f (outvar x))")]
        [TestCase("f(name: 1)", "(call f (name: 1))")]
        [TestCase("x++", "(post++ x)")]
        [TestCase("--x", "(pre-- x)")]
        public void Postfix(string text, string expected) =>
            Assert.AreEqual(expected, ParseToSExpr(text));

        // ---------------------------------------------------------------- generic vs less-than

        [TestCase("Get<int>()", "(call<Int32> Get)")]
        [TestCase("Get<List<int>>()", "(call<List<Int32>> Get)")]
        [TestCase("Get<int[]>()", "(call<Int32[]> Get)")]
        [TestCase("obj.Get<int>(1)", "(call<Int32> (. obj Get) 1)")]
        [TestCase("a < b", "(< a b)")]
        [TestCase("a < b > c", "(> (< a b) c)")]
        [TestCase("F(a < b, c > d)", "(call F (< a b) (> c d))")]
        public void GenericDisambiguation(string text, string expected) =>
            Assert.AreEqual(expected, ParseToSExpr(text));

        // ---------------------------------------------------------------- cast vs grouping

        [TestCase("(long)x", "(cast Int64 x)")]
        [TestCase("(int)3.9", "(cast Int32 3.9)")]
        [TestCase("(List<int>)x", "(cast List<Int32> x)")]
        [TestCase("(int[])x", "(cast Int32[] x)")]
        [TestCase("(T)x", "(cast T x)")]
        [TestCase("(a)", "a")]
        [TestCase("(a) + b", "(+ a b)")]
        [TestCase("(a)(b)", "(call a b)")]
        [TestCase("(a.b)", "(. a b)")]
        public void CastDisambiguation(string text, string expected) =>
            Assert.AreEqual(expected, ParseToSExpr(text));

        // ---------------------------------------------------------------- assignment

        [TestCase("x = 1", "(= x 1)")]
        [TestCase("x = y = 1", "(= x (= y 1))")]
        [TestCase("x += 1", "(+= x 1)")]
        [TestCase("a[0] = 99", "(= (index a 0) 99)")]
        [TestCase("a.b = 1", "(= (. a b) 1)")]
        [TestCase("x <<= 2", "(<<= x 2)")]
        [TestCase("x >>= 2", "(>>= x 2)")]
        [TestCase("x ??= y", "(??= x y)")]
        public void Assignment(string text, string expected) =>
            Assert.AreEqual(expected, ParseToSExpr(text));

        [Test]
        public void AssignmentToLiteral_IsError()
        {
            var ex = Assert.Throws<PraxisParseException>(() => ParseToSExpr("1 = 2"));
            Assert.AreEqual(ErrorCodes.InvalidAssignmentTarget, ex.Code);
        }

        // ---------------------------------------------------------------- is / as / typeof / new

        [TestCase("x is string", "(is x String)")]
        [TestCase("x is List<int> list", "(is x List<Int32> list)")]
        [TestCase("x as string", "(as x String)")]
        [TestCase("typeof(int)", "(typeof Int32)")]
        [TestCase("typeof(List<List<int>>)", "(typeof List<List<Int32>>)")]
        [TestCase("typeof(int[])", "(typeof Int32[])")]
        [TestCase("default(int)", "(default Int32)")]
        [TestCase("nameof(a.b)", "(nameof (. a b))")]
        public void TypeExpressions(string text, string expected) =>
            Assert.AreEqual(expected, ParseToSExpr(text));

        [TestCase("new Foo(1)", "(new Foo 1)")]
        [TestCase("new List<int>()", "(new List<Int32>)")]
        [TestCase("new int[3]", "(newarr Int32[3])")]
        [TestCase("new int[] { 1, 2 }", "(newarr Int32[] {1 2})")]
        [TestCase("new[] { 1, 2 }", "(newarr var[] {1 2})")]
        [TestCase("new Foo { A = 1, B = 2 }", "(new Foo (objinit (A = 1) (B = 2)))")]
        [TestCase("new List<int> { 1, 2 }", "(new List<Int32> (colinit 1 2))")]
        [TestCase("new Foo(1) { A = 2 }", "(new Foo 1 (objinit (A = 2)))")]
        public void Creation(string text, string expected) =>
            Assert.AreEqual(expected, ParseToSExpr(text));

        // ---------------------------------------------------------------- lambdas & interpolation

        [TestCase("x => x + 1", "(lambda (x) (+ x 1))")]
        [TestCase("(a, b) => a + b", "(lambda (a b) (+ a b))")]
        [TestCase("() => 1", "(lambda () 1)")]
        [TestCase("list.Where(x => x.hp < 10)", "(call (. list Where) (lambda (x) (< (. x hp) 10)))")]
        public void Lambdas(string text, string expected) =>
            Assert.AreEqual(expected, ParseToSExpr(text));

        [TestCase("$\"a{x}b\"", "(interp \"a\" {x} \"b\")")]
        [TestCase("$\"{x:F2}\"", "(interp {x:F2})")]
        [TestCase("$\"{x,10}\"", "(interp {x,10})")]
        [TestCase("$\"{a.b()}\"", "(interp {(call (. a b))})")]
        public void InterpolatedStrings(string text, string expected) =>
            Assert.AreEqual(expected, ParseToSExpr(text));

        [Test]
        public void Dump_Backquote() =>
            Assert.AreEqual("(dump (. a b))", ParseToSExpr("`a.b"));

        // ---------------------------------------------------------------- statements

        [TestCase("var x = 1", "(decl var x 1)")]
        [TestCase("var x", "(decl var x)")]
        [TestCase("int x = 1", "(decl Int32 x 1)")]
        [TestCase("List<int> xs = null", "(decl List<Int32> xs null)")]
        [TestCase("using System.Linq", "(using System.Linq)")]
        [TestCase("var a = 1; a + 1", "(decl var a 1); (+ a 1)")]
        public void Statements(string text, string expected) =>
            Assert.AreEqual(expected, ParseSubmissionToSExpr(text));

        [TestCase("if (a) b; else c", "(if a b c)")]
        [TestCase("if (a) { b; c; }", "(if a (block b c))")]
        [TestCase("while (a) b", "(while a b)")]
        [TestCase("for (var i = 0; i < 10; i++) { sum += i; }",
            "(for (decl var i 0) (< i 10) ((post++ i)) (block (+= sum i)))")]
        [TestCase("for (;;) break", "(for () () () (break))")]
        [TestCase("foreach (var x in xs) total += x", "(foreach x xs (+= total x))")]
        [TestCase("foreach (int x in xs) { continue; }", "(foreach x xs (block (continue)))")]
        public void ControlFlow(string text, string expected) =>
            Assert.AreEqual(expected, ParseSubmissionToSExpr(text));

        // ---------------------------------------------------------------- errors

        [Test]
        public void TrailingTokens_IsHardError()
        {
            // a naive interpreter silently dropped everything after '1 ==' — must be a hard error now
            var ex = Assert.Throws<PraxisParseException>(() => ParseSubmissionToSExpr("1 2"));
            Assert.AreEqual(ErrorCodes.TrailingTokens, ex.Code);
        }

        [Test]
        public void ReservedKeyword_TargetedMessage()
        {
            var ex = Assert.Throws<PraxisParseException>(() => ParseToSExpr("await task"));
            Assert.AreEqual(ErrorCodes.UnsupportedConstruct, ex.Code);
            StringAssert.Contains("GetAwaiter", ex.Message);
        }

        [Test]
        public void SwitchReserved()
        {
            var ex = Assert.Throws<PraxisParseException>(() => ParseSubmissionToSExpr("switch (a) {}"));
            Assert.AreEqual(ErrorCodes.UnsupportedConstruct, ex.Code);
            StringAssert.Contains("if/else", ex.Message);
        }

        [Test]
        public void MissingCloseParen_Positioned()
        {
            var ex = Assert.Throws<PraxisParseException>(() => ParseToSExpr("f(1, 2"));
            Assert.AreEqual(ErrorCodes.UnexpectedEndOfInput, ex.Code);
        }

        [Test]
        public void UsingStatement_TargetedError()
        {
            var ex = Assert.Throws<PraxisParseException>(() => ParseSubmissionToSExpr("using (var f = Open()) {}"));
            Assert.AreEqual(ErrorCodes.UnsupportedConstruct, ex.Code);
        }
    }
}
