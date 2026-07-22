using NUnit.Framework;
using Praxis.Errors;

namespace Praxis.Tests
{
    /// <summary>
    /// Contract: constructs deliberately outside the runtime's scope (per the language matrix)
    /// must fail loudly with a positioned, targeted diagnostic — never be silently dropped or
    /// mis-parsed. This pins the hint text so the "fails loudly, points at the workaround"
    /// promise can't regress as the parser evolves.
    /// </summary>
    public sealed class UnsupportedConstructTests
    {
        private PraxisRuntime _runtime;

        [SetUp]
        public void SetUp() => _runtime = new PraxisRuntime(initialUsings: new[] { "System" });

        private PraxisParseException Reject(string source) =>
            Assert.Throws<PraxisParseException>(() => _runtime.Evaluate(source));

        private void RejectWith(string source, string mustContain)
        {
            var ex = Reject(source);
            Assert.AreEqual(ErrorCodes.UnsupportedConstruct, ex.Code,
                $"'{source}' should be reported as an unsupported construct");
            StringAssert.Contains(mustContain, ex.Message);
        }

        // ---- exception handling
        [Test] public void Try_Rejected() => RejectWith("try { } catch { }", "exception handling");
        [Test] public void Throw_Rejected() => RejectWith("throw new System.Exception()", "exception handling");

        // ---- control-flow forms outside the supported set
        [Test] public void Switch_SuggestsIfElse() => RejectWith("switch (1) { }", "if/else");
        [Test] public void DoWhile_SuggestsWhile() => RejectWith("do { } while (true)", "while");
        [Test] public void Goto_Rejected() => RejectWith("goto label", "goto");

        // ---- return (REPL uses last-statement value)
        [Test] public void Return_ExplainsLastStatement() => RejectWith("return 5", "last statement");

        // ---- type declarations
        [Test] public void Class_Rejected() => RejectWith("class Foo { }", "type declarations");
        [Test] public void Struct_Rejected() => RejectWith("struct S { }", "type declarations");
        [Test] public void Enum_Rejected() => RejectWith("enum E { A }", "type declarations");
        [Test] public void Namespace_Rejected() => RejectWith("namespace N { }", "type declarations");

        // ---- keywords with no targeted hint still fail loudly and name the word
        [Test] public void Checked_Rejected() => RejectWith("checked(1 + 1)", "checked");
        [Test] public void Unchecked_Rejected() => RejectWith("unchecked(1 + 1)", "unchecked");
        [Test] public void Unsafe_Rejected() => RejectWith("unsafe { }", "unsafe");
        [Test] public void Lock_Rejected() => RejectWith("lock (x) { }", "lock");

        // ---- ref (out is supported, ref is not)
        [Test] public void Ref_MentionsOut() => RejectWith("ref int x = ref y", "out");

        // ---- a positioned span is always attached (not the default 0,0)
        [Test]
        public void Diagnostic_CarriesPosition()
        {
            var ex = Reject("1 + 1; try { } catch { }");
            Assert.Greater(ex.Span.Start, 0, "the diagnostic should point at the offending token");
        }
    }
}
