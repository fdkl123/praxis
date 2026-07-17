using System.Linq;
using Ecs.Feval.Errors;
using Ecs.Feval.Syntax;
using Ecs.Feval.Text;
using NUnit.Framework;

namespace Ecs.Feval.Tests
{
    public sealed class LexerTests
    {
        private static Token[] Lex(string text) =>
            Lexer.Tokenize(new SourceText(text)).Where(t => t.Kind != TokenKind.EndOfFile).ToArray();

        private static Token LexSingle(string text)
        {
            var tokens = Lex(text);
            Assert.AreEqual(1, tokens.Length, $"expected a single token for '{text}'");
            return tokens[0];
        }

        // ---------------------------------------------------------------- numbers

        [TestCase("0", 0)]
        [TestCase("42", 42)]
        [TestCase("1_000_000", 1000000)]
        [TestCase("0x1F", 31)]
        [TestCase("0b101", 5)]
        [TestCase("2147483647", int.MaxValue)]
        public void IntLiterals(string text, int expected)
        {
            var token = LexSingle(text);
            Assert.AreEqual(TokenKind.NumberLiteral, token.Kind);
            Assert.IsInstanceOf<int>(token.Value);
            Assert.AreEqual(expected, (int)token.Value);
        }

        [Test]
        public void UnsuffixedMagnitudeTyping()
        {
            Assert.IsInstanceOf<uint>(LexSingle("2147483648").Value);     // > int.MaxValue
            Assert.IsInstanceOf<long>(LexSingle("4294967296").Value);     // > uint.MaxValue
            Assert.IsInstanceOf<ulong>(LexSingle("9223372036854775808").Value); // > long.MaxValue
        }

        [Test]
        public void IntegerSuffixes()
        {
            Assert.IsInstanceOf<long>(LexSingle("1L").Value);
            Assert.IsInstanceOf<uint>(LexSingle("1u").Value);
            Assert.IsInstanceOf<ulong>(LexSingle("1UL").Value);
            Assert.IsInstanceOf<ulong>(LexSingle("1lu").Value);
        }

        [Test]
        public void RealLiterals_DoubleIsDefault()
        {
            Assert.IsInstanceOf<double>(LexSingle("1.5").Value);
            Assert.AreEqual(1.5, (double)LexSingle("1.5").Value);
            Assert.IsInstanceOf<float>(LexSingle("1.5f").Value);
            Assert.IsInstanceOf<double>(LexSingle("1.5d").Value);
            Assert.IsInstanceOf<decimal>(LexSingle("1.5m").Value);
            Assert.IsInstanceOf<float>(LexSingle("2f").Value);
            Assert.AreEqual(1500.0, (double)LexSingle("1.5e3").Value);
            Assert.AreEqual(0.015, (double)LexSingle("1.5e-2").Value);
            Assert.AreEqual(0.5, (double)LexSingle(".5").Value);
        }

        [Test]
        public void DotAfterIntIsMemberAccess_NotReal()
        {
            var tokens = Lex("1.ToString()");
            Assert.AreEqual(TokenKind.NumberLiteral, tokens[0].Kind);
            Assert.AreEqual(TokenKind.Dot, tokens[1].Kind);
            Assert.AreEqual(TokenKind.Identifier, tokens[2].Kind);
        }

        // ---------------------------------------------------------------- strings & chars

        [Test]
        public void StringEscapes()
        {
            Assert.AreEqual("a\nb\t\"c\"\\", LexSingle("\"a\\nb\\t\\\"c\\\"\\\\\"").Value);
            Assert.AreEqual("中", LexSingle("\"\\u4e2d\"").Value);
        }

        [Test]
        public void VerbatimString()
        {
            Assert.AreEqual(@"c:\temp", LexSingle("@\"c:\\temp\"").Value);
            Assert.AreEqual("say \"hi\"", LexSingle("@\"say \"\"hi\"\"\"").Value);
        }

        [Test]
        public void CharLiterals()
        {
            Assert.AreEqual('a', LexSingle("'a'").Value);
            Assert.AreEqual('\n', LexSingle("'\\n'").Value);
            Assert.AreEqual('\'', LexSingle("'\\''").Value);
        }

        [Test]
        public void UnterminatedString_Positioned()
        {
            var ex = Assert.Throws<FevalParseException>(() => Lex("\"abc"));
            Assert.AreEqual(ErrorCodes.UnterminatedString, ex.Code);
        }

        // ---------------------------------------------------------------- interpolation

        [Test]
        public void InterpolatedString_Structure()
        {
            var token = LexSingle("$\"a{x}b{y:F2}c{z,10}d\"");
            var data = (InterpolatedStringData)token.Value;
            Assert.AreEqual(7, data.Parts.Count);
            Assert.AreEqual("a", data.Parts[0].Text);
            Assert.IsNull(data.Parts[1].Text);
            Assert.AreEqual("b", data.Parts[2].Text);
            Assert.AreEqual("F2", data.Parts[3].Format);
            Assert.AreEqual("c", data.Parts[4].Text);
            Assert.IsTrue(data.Parts[5].HasAlignment);
            Assert.AreEqual("d", data.Parts[6].Text);
        }

        [Test]
        public void InterpolatedString_BraceEscapes()
        {
            var token = LexSingle("$\"{{literal}}\"");
            var data = (InterpolatedStringData)token.Value;
            Assert.AreEqual(1, data.Parts.Count);
            Assert.AreEqual("{literal}", data.Parts[0].Text);
        }

        [Test]
        public void InterpolatedString_NestedBracesAndStrings()
        {
            // ternary needs parens per C#; nested string with '}' inside
            var token = LexSingle("$\"{(a ? \"x}\" : \"y\")}\"");
            var data = (InterpolatedStringData)token.Value;
            Assert.AreEqual(1, data.Parts.Count);
            Assert.IsNull(data.Parts[0].Text);
        }

        // ---------------------------------------------------------------- operators & trivia

        [Test]
        public void MultiCharOperators()
        {
            var kinds = Lex("?? ?. ??= == != <= >= && || << <<= => += ++").Select(t => t.Kind).ToArray();
            CollectionAssert.AreEqual(new[]
            {
                TokenKind.QuestionQuestion, TokenKind.QuestionDot, TokenKind.QuestionQuestionEquals,
                TokenKind.EqualsEquals, TokenKind.BangEquals, TokenKind.LessThanEquals,
                TokenKind.GreaterThanEquals, TokenKind.AmpersandAmpersand, TokenKind.PipePipe,
                TokenKind.LessThanLessThan, TokenKind.LessThanLessThanEquals, TokenKind.Arrow,
                TokenKind.PlusEquals, TokenKind.PlusPlus,
            }, kinds);
        }

        [Test]
        public void GreaterThanNeverMerges()
        {
            // '>>' must stay two '>' tokens so nested generics close cleanly
            var kinds = Lex("a >> b").Select(t => t.Kind).ToArray();
            CollectionAssert.AreEqual(new[]
            {
                TokenKind.Identifier, TokenKind.GreaterThan, TokenKind.GreaterThan, TokenKind.Identifier,
            }, kinds);
        }

        [Test]
        public void Comments()
        {
            Assert.AreEqual(0, Lex("# line comment").Length);
            Assert.AreEqual(0, Lex("// line comment").Length);
            Assert.AreEqual(2, Lex("a /* mid */ b").Length);
        }

        [Test]
        public void KeywordsAndIdentifiers()
        {
            Assert.AreEqual(TokenKind.VarKeyword, LexSingle("var").Kind);
            Assert.AreEqual(TokenKind.TrueKeyword, LexSingle("true").Kind);
            Assert.AreEqual(TokenKind.PredefinedType, LexSingle("int").Kind);
            Assert.AreEqual(typeof(int), LexSingle("int").Value);
            Assert.AreEqual(TokenKind.ReservedKeyword, LexSingle("await").Kind);
            Assert.AreEqual(TokenKind.Identifier, LexSingle("@class").Kind);
            Assert.AreEqual("class", LexSingle("@class").Value);
            Assert.AreEqual(TokenKind.Identifier, LexSingle("_foo1").Kind);
        }

        [Test]
        public void IllegalCharacter_Positioned()
        {
            var ex = Assert.Throws<FevalParseException>(() => Lex("a §"));
            Assert.AreEqual(ErrorCodes.IllegalCharacter, ex.Code);
            Assert.AreEqual(2, ex.Span.Start);
        }

        [Test]
        public void TokenSpansAreExact()
        {
            var tokens = Lex("foo + 42");
            Assert.AreEqual(new TextSpan(0, 3), tokens[0].Span);
            Assert.AreEqual(new TextSpan(4, 1), tokens[1].Span);
            Assert.AreEqual(new TextSpan(6, 2), tokens[2].Span);
        }
    }
}
