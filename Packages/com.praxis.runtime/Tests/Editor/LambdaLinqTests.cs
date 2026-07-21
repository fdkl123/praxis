using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Praxis.Tests
{
    /// <summary>Core-E: lambdas, delegates, extension methods, LINQ method syntax, initializers.</summary>
    public sealed class LambdaLinqTests
    {
        private PraxisRuntime _runtime;

        public sealed class Unit
        {
            public string name;
            public int hp;
            public Unit(string name, int hp)
            {
                this.name = name;
                this.hp = hp;
            }
        }

        public sealed class Config
        {
            public string Key { get; set; }
            public int Value;
        }

        [SetUp]
        public void SetUp()
        {
            _runtime = new PraxisRuntime(initialUsings: new[]
            {
                "System", "System.Collections.Generic", "System.Linq", "Praxis.Tests",
            });
            _runtime.MainSession.Globals.Declare("units", new List<Unit>
            {
                new Unit("tank", 100),
                new Unit("scout", 8),
                new Unit("medic", 5),
            }, typeof(List<Unit>));
            _runtime.MainSession.Globals.Declare("nums", new List<int> { 5, 3, 8, 1 }, typeof(List<int>));
        }

        private object Eval(string text) => _runtime.Evaluate(text).Value;

        // ---------------------------------------------------------------- delegates

        [Test]
        public void LambdaToTypedDelegate_Declaration()
        {
            Assert.AreEqual(6, Eval("Func<int, int> dbl = x => x * 2; dbl(3)"));
        }

        [Test]
        public void LambdaCapturesOuterVariables()
        {
            Assert.AreEqual(15, Eval("var bonus = 5; Func<int, int> add = x => x + bonus; add(10)"));
        }

        [Test]
        public void LambdaAsComparison_ListSort()
        {
            Assert.AreEqual(1, Eval("nums.Sort((a, b) => a.CompareTo(b)); nums[0]"));
        }

        [Test]
        public void LambdaAsPredicate_ListFind()
        {
            Assert.AreEqual(8, Eval("nums.Find(x => x > 5)"));
        }

        // ---------------------------------------------------------------- LINQ (the acceptance chain)

        [Test]
        public void Linq_WhereSelect_FullChain()
        {
            // the Core-E acceptance criterion from the plan
            var result = Eval("units.Where(x => x.hp < 10).Select(x => x.name).ToList()");
            var list = (System.Collections.IList)result;
            Assert.AreEqual(2, list.Count);
            Assert.AreEqual("scout", list[0]);
            Assert.AreEqual("medic", list[1]);
        }

        [Test]
        public void Linq_CountAndFirst()
        {
            Assert.AreEqual(3, Eval("units.Count()"));
            Assert.AreEqual(2, Eval("units.Count(x => x.hp < 10)"));
            Assert.AreEqual("tank", Eval("units.First(u => u.hp > 50).name"));
        }

        [Test]
        public void Linq_OrderBy()
        {
            Assert.AreEqual("medic", Eval("units.OrderBy(u => u.hp).First().name"));
        }

        [Test]
        public void Linq_SumAndAny()
        {
            Assert.AreEqual(113, Eval("units.Sum(u => u.hp)"));
            Assert.AreEqual(true, Eval("units.Any(u => u.name == \"scout\")"));
            Assert.AreEqual(17, Eval("nums.Sum()"));
        }

        [Test]
        public void Linq_OnArrays()
        {
            Assert.AreEqual(2, Eval("new[] { 1, 2, 3 }.Where(x => x < 3).Count()"));
        }

        [Test]
        public void Linq_ProjectionResultTypeInferred()
        {
            // Select's TResult is recovered by sampling the selector, so the projected
            // sequence is IEnumerable<int> and Sum/Max resolve (differential-test regression).
            Assert.AreEqual(12, Eval("new[] { 1, 2, 3 }.Select(x => x * 2).Sum()"));
            Assert.AreEqual(6, Eval("new[] { 1, 2, 3 }.Select(x => x * 2).Max()"));
        }

        [Test]
        public void ExtensionMethod_RequiresUsing()
        {
            var isolated = new PraxisRuntime(initialUsings: new[] { "System", "System.Collections.Generic" });
            isolated.MainSession.Globals.Declare("xs", new List<int> { 1 }, typeof(List<int>));
            Assert.Throws<Errors.PraxisBindException>(() => isolated.Evaluate("xs.Any()"));
            isolated.Evaluate("using System.Linq");
            Assert.AreEqual(true, isolated.Evaluate("xs.Any()").Value);
        }

        // ---------------------------------------------------------------- initializers & named args

        [Test]
        public void ObjectInitializer()
        {
            Assert.AreEqual("k", Eval("var c = new LambdaLinqTests.Config { Key = \"k\", Value = 3 }; c.Key"));
            Assert.AreEqual(3, Eval("c.Value"));
        }

        [Test]
        public void CollectionInitializer()
        {
            Assert.AreEqual(3, Eval("new List<int> { 7, 8, 9 }.Count"));
            Assert.AreEqual(8, Eval("new List<int> { 7, 8, 9 }[1]"));
        }

        [Test]
        public void ConstructorPlusInitializer()
        {
            Assert.AreEqual(2, Eval("new List<int>(10) { 1, 2 }.Count"));
        }

        [Test]
        public void NamedArguments()
        {
            Assert.AreEqual("b-a", Eval("string.Join(\"-\", new[] { \"b\", \"a\" })"));
            Assert.AreEqual("xyx", Eval("\"xax\".Replace(oldChar: 'a', newChar: 'y')"));
        }

        // ---------------------------------------------------------------- statements + lambdas together

        [Test]
        public void RuntimeAutomation_Scenario()
        {
            // the "batch modify objects" shape from the vision doc
            var script = @"
                var weak = units.Where(u => u.hp < 10).ToList();
                foreach (var u in weak) { u.hp += 100; }
                units.Min(u => u.hp)";
            Assert.AreEqual(100, Eval(script));
        }
    }
}
