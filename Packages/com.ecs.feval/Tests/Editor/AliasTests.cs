using NUnit.Framework;

namespace Ecs.Feval.Tests
{
    /// <summary>M5: session aliases/macros expanded by the pipeline preprocess stage.</summary>
    public sealed class AliasTests
    {
        private FevalRuntime _runtime;

        public sealed class Player
        {
            public int health = 42;
            public string name = "Hero";
        }

        public static class Inventory
        {
            public static string LastAdded;
            public static int Add(string item) { LastAdded = item; return item.Length; }
        }

        [SetUp]
        public void SetUp()
        {
            _runtime = new FevalRuntime(initialUsings: new[] { "System", "Ecs.Feval.Tests" });
            _runtime.MainSession.Globals.Declare("player", new Player(), typeof(Player));
        }

        private object Eval(string text) => _runtime.Evaluate(text).Value;

        [Test]
        public void PlainAlias_ExpandsBareName()
        {
            _runtime.MainSession.Aliases["hp"] = "player.health";
            Assert.AreEqual(42, Eval("hp"));
        }

        [Test]
        public void PlainAlias_KeepsTrailingMemberAccess()
        {
            _runtime.MainSession.Aliases["p"] = "player";
            Assert.AreEqual("Hero", Eval("p.name"));
        }

        [Test]
        public void Macro_SplicesArgumentAtMarker()
        {
            _runtime.MainSession.Aliases["give"] = "Ecs.Feval.Tests.AliasTests.Inventory.Add($*)";
            Assert.AreEqual(5, Eval("give \"sword\""));
            Assert.AreEqual("sword", Inventory.LastAdded);
        }

        [Test]
        public void NonAliasInput_Untouched()
        {
            _runtime.MainSession.Aliases["hp"] = "player.health";
            Assert.AreEqual(3, Eval("1 + 2"));
        }

        [Test]
        public void UndefinedAlias_Untouched()
        {
            Assert.AreEqual(42, Eval("player.health"));
        }

        [Test]
        public void Alias_DoesNotRecurse()
        {
            // expansion referencing another alias name expands only once
            _runtime.MainSession.Aliases["a"] = "b";
            _runtime.MainSession.Aliases["b"] = "player.health";
            var ex = Assert.Throws<Errors.FevalBindException>(() => Eval("a"));
            StringAssert.Contains("'b'", ex.Message); // 'a'→'b', not 'a'→'b'→player.health
        }

        [Test]
        public void ChildSessionInheritsAliasesSnapshot()
        {
            _runtime.MainSession.Aliases["hp"] = "player.health";
            var (session, pipeline) = _runtime.CreateSession("child");
            session.Globals.Declare("player", new Player(), typeof(Player));
            Assert.AreEqual(42, pipeline.Evaluate("hp").Value);
        }
    }
}
