using Ecs.Feval.Errors;
using Ecs.Feval.Text;
using NUnit.Framework;

namespace Ecs.Feval.Tests
{
    public sealed class SkeletonTests
    {
        [Test]
        public void SourceText_MapsOffsetsToPositions()
        {
            var text = new SourceText("abc\ndef\r\nghi");
            Assert.AreEqual((1, 1), text.GetPosition(0));
            Assert.AreEqual((1, 4), text.GetPosition(3));
            Assert.AreEqual((2, 1), text.GetPosition(4));
            Assert.AreEqual((2, 4), text.GetPosition(7));
            Assert.AreEqual((3, 1), text.GetPosition(9));
            Assert.AreEqual("def", text.GetLineText(2));
        }

        [Test]
        public void Diagnostic_RendersCaretUnderSpan()
        {
            var source = new SourceText("player.pos == 1");
            var diagnostic = new Diagnostic(ErrorCodes.UnexpectedToken, "test message", new TextSpan(11, 2));
            var rendered = diagnostic.Render(source);
            StringAssert.Contains("(1,12): FE0201: test message", rendered);
            StringAssert.Contains("player.pos == 1", rendered);
            StringAssert.Contains("           ^^", rendered);
        }

        [Test]
        public void TextSpan_BoundsAndContainment()
        {
            var span = TextSpan.FromBounds(3, 7);
            Assert.AreEqual(3, span.Start);
            Assert.AreEqual(4, span.Length);
            Assert.IsTrue(span.Contains(3));
            Assert.IsTrue(span.Contains(6));
            Assert.IsFalse(span.Contains(7));
        }
    }
}
