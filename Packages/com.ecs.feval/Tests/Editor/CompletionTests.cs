using System.Linq;
using Ecs.Feval.Completion;
using NUnit.Framework;

namespace Ecs.Feval.Tests
{
    /// <summary>M5: completion for member access and identifier prefixes.</summary>
    public sealed class CompletionTests
    {
        public sealed class Player
        {
            public int health;
            public int healthMax;
            public string name;
            public void Heal(int amount) { }
        }

        private FevalRuntime _runtime;
        private CompletionProvider _completion;

        [SetUp]
        public void SetUp()
        {
            _runtime = new FevalRuntime(initialUsings: new[] { "System", "Ecs.Feval.Tests" });
            _runtime.MainSession.Globals.Declare("player", new Player(), typeof(Player));
            _runtime.MainSession.Globals.Declare("counter", 5, typeof(int));
            _completion = new CompletionProvider(_runtime.MainSession);
        }

        private string[] Labels(string text) =>
            _completion.Complete(text).Select(i => i.Label).ToArray();

        // ---------------------------------------------------------------- split

        [TestCase("player.hea", "player", "hea", true)]
        [TestCase("pla", "", "pla", false)]
        [TestCase("player.transform.pos", "player.transform", "pos", true)]
        [TestCase("f().ba", "f()", "ba", true)]
        public void SplitAtCaret(string text, string receiver, string partial, bool isMember)
        {
            var (r, p, m) = CompletionProvider.SplitAtCaret(text);
            Assert.AreEqual(receiver, r);
            Assert.AreEqual(partial, p);
            Assert.AreEqual(isMember, m);
        }

        // ---------------------------------------------------------------- member completion

        [Test]
        public void InstanceMembers_OfVariable()
        {
            var labels = Labels("player.");
            CollectionAssert.Contains(labels, "health");
            CollectionAssert.Contains(labels, "healthMax");
            CollectionAssert.Contains(labels, "name");
            CollectionAssert.Contains(labels, "Heal");
        }

        [Test]
        public void MemberPrefix_Filters()
        {
            var labels = Labels("player.hea");
            CollectionAssert.Contains(labels, "health");
            CollectionAssert.Contains(labels, "healthMax");
            Assert.IsFalse(labels.Contains("name"));
        }

        [Test]
        public void MethodItems_InsertOpenParen()
        {
            var heal = _completion.Complete("player.Heal").Single(i => i.Label == "Heal");
            Assert.AreEqual(CompletionKind.Method, heal.Kind);
            Assert.AreEqual("Heal(", heal.Insert);
        }

        [Test]
        public void StaticMembers_OfType()
        {
            var labels = Labels("int.Max");
            CollectionAssert.Contains(labels, "MaxValue");
        }

        [Test]
        public void ChainedMember_OnStringLiteral()
        {
            var labels = Labels("\"hello\".Sub");
            CollectionAssert.Contains(labels, "Substring");
        }

        [Test]
        public void NoPropertyAccessorsLeak()
        {
            var labels = Labels("player.");
            Assert.IsFalse(labels.Any(l => l.StartsWith("get_") || l.StartsWith("set_")));
        }

        // ---------------------------------------------------------------- prefix completion

        [Test]
        public void Prefix_CompletesVariables()
        {
            var labels = Labels("play");
            CollectionAssert.Contains(labels, "player");
        }

        [Test]
        public void Prefix_CompletesKeywords()
        {
            var labels = Labels("fore");
            CollectionAssert.Contains(labels, "foreach");
        }

        [Test]
        public void Prefix_CompletesImportedTypes()
        {
            var labels = Labels("Player");
            CollectionAssert.Contains(labels, "Player");
        }

        [Test]
        public void UnresolvableReceiver_ReturnsEmpty()
        {
            Assert.IsEmpty(_completion.Complete("nonsense123.foo"));
        }
    }
}
