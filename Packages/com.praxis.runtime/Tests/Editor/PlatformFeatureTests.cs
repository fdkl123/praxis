using System;
using System.Threading.Tasks;
using NUnit.Framework;

namespace Praxis.Tests
{
    /// <summary>M5 platform features: builtins, tuples, Task interop.</summary>
    public sealed class PlatformFeatureTests
    {
        private PraxisRuntime _runtime;

        public static class TaskSource
        {
            public static Task<int> Answer() => Task.FromResult(42);
        }

        [SetUp]
        public void SetUp()
        {
            _runtime = new PraxisRuntime(initialUsings: new[]
            {
                "System", "System.Threading.Tasks", "Praxis.Tests",
            });
        }

        private object Eval(string text) => _runtime.Evaluate(text).Value;

        // ---------------------------------------------------------------- builtins

        [Test]
        public void Vars_ListsSessionVariables()
        {
            Eval("var alpha = 42");
            var listing = (string)Eval("vars");
            StringAssert.Contains("alpha", listing);
            StringAssert.Contains("42", listing);
        }

        [Test]
        public void Usings_ListsImports()
        {
            StringAssert.Contains("System.Threading.Tasks", (string)Eval("usings"));
        }

        [Test]
        public void Help_AutoInvokesOnBareReference()
        {
            StringAssert.Contains("Praxis2", (string)Eval("help"));
        }

        [Test]
        public void UserVariableShadowsBuiltin()
        {
            Eval("var vars = 5");
            Assert.AreEqual(5, Eval("vars"));
        }

        // ---------------------------------------------------------------- tuples (P2)

        [Test]
        public void TupleLiteral()
        {
            Assert.AreEqual((1, "a"), Eval("(1, \"a\")"));
            Assert.AreEqual(1, Eval("(1, \"a\").Item1"));
            Assert.AreEqual("a", Eval("(1, 2.5, \"a\").Item3"));
        }

        [Test]
        public void TupleInVariable()
        {
            Assert.AreEqual(3, Eval("var pair = (3, \"x\"); pair.Item1"));
        }

        [Test]
        public void NullableMembers()
        {
            // a boxed nullable erases to its underlying type at runtime; Value/HasValue must
            // be served from the static type (differential-test regression)
            Assert.AreEqual(5, Eval("((int?)5).Value"));
            Assert.AreEqual(true, Eval("((int?)5).HasValue"));
            Assert.AreEqual(false, Eval("((int?)null).HasValue"));
            Assert.AreEqual(5, Eval("(int?)null ?? 5"));
        }

        [Test]
        public void GroupingStillWorks()
        {
            Assert.AreEqual(9, Eval("(1 + 2) * 3"));
        }

        // ---------------------------------------------------------------- Task interop (P2 boundary)

        [Test]
        public void TaskResult_Works()
        {
            Assert.AreEqual(42, Eval("PlatformFeatureTests.TaskSource.Answer().Result"));
        }

        [Test]
        public void GetAwaiterGetResult_Works()
        {
            Assert.AreEqual(42, Eval("PlatformFeatureTests.TaskSource.Answer().GetAwaiter().GetResult()"));
        }

        [Test]
        public void TaskStatus_Readable()
        {
            Assert.AreEqual(TaskStatus.RanToCompletion,
                Eval("PlatformFeatureTests.TaskSource.Answer().Status"));
        }

        [Test]
        public void Await_GivesTargetedError()
        {
            var ex = Assert.Throws<Errors.PraxisParseException>(() => Eval("await PlatformFeatureTests.TaskSource.Answer()"));
            StringAssert.Contains("GetAwaiter", ex.Message);
        }
    }
}
