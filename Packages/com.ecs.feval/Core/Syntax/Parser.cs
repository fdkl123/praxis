using System.Collections.Generic;
using Ecs.Feval.Errors;
using Ecs.Feval.Text;

namespace Ecs.Feval.Syntax
{
    /// <summary>
    /// Recursive-descent parser over the full token stream. Split across partial files:
    /// Parser.cs (cursor), Parser.Types.cs (type syntax), Parser.Expressions.cs (Pratt
    /// expression layer), Parser.Statements.cs (statement/control-flow layer).
    ///
    /// Contract: nothing is ever silently dropped — any unconsumed token is a hard,
    /// positioned error.
    /// </summary>
    public sealed partial class Parser
    {
        private readonly SourceText _source;
        private readonly List<Token> _tokens;
        private int _position;

        private Parser(SourceText source, List<Token> tokens)
        {
            _source = source;
            _tokens = tokens;
        }

        /// <summary>Parses a full submission (statement sequence).</summary>
        public static SubmissionSyntax Parse(SourceText source)
        {
            var parser = new Parser(source, Lexer.Tokenize(source));
            return parser.ParseSubmission();
        }

        /// <summary>Parses a single expression that must consume the whole input.</summary>
        public static ExpressionSyntax ParseExpressionText(SourceText source)
        {
            var parser = new Parser(source, Lexer.Tokenize(source));
            var expr = parser.ParseExpression();
            parser.ExpectEndOfInput();
            return expr;
        }

        // ---------------------------------------------------------------- cursor

        private Token Current => _tokens[_position];
        private Token Peek(int offset = 1)
        {
            var index = _position + offset;
            return index < _tokens.Count ? _tokens[index] : _tokens[_tokens.Count - 1];
        }

        private Token Advance()
        {
            var token = Current;
            if (_position < _tokens.Count - 1)
                _position++;
            return token;
        }

        private bool TryMatch(TokenKind kind, out Token token)
        {
            if (Current.Kind == kind)
            {
                token = Advance();
                return true;
            }
            token = default;
            return false;
        }

        private bool TryMatch(TokenKind kind) => TryMatch(kind, out _);

        private Token Expect(TokenKind kind, string what)
        {
            if (Current.Kind == kind)
                return Advance();
            throw UnexpectedTokenError(what);
        }

        private void ExpectEndOfInput()
        {
            if (Current.Kind != TokenKind.EndOfFile)
                throw new FevalParseException(ErrorCodes.TrailingTokens,
                    $"unexpected '{Current.Text}' after expression", Current.Span);
        }

        /// <summary>Two '>' tokens with no whitespace between them.</summary>
        private bool IsRightShift() =>
            Current.Kind == TokenKind.GreaterThan &&
            Peek().Kind == TokenKind.GreaterThan &&
            Current.Span.End == Peek().Span.Start;

        /// <summary>'>' immediately followed by '>=' — a '>>=' compound assignment.</summary>
        private bool IsRightShiftEquals() =>
            Current.Kind == TokenKind.GreaterThan &&
            Peek().Kind == TokenKind.GreaterThanEquals &&
            Current.Span.End == Peek().Span.Start;

        // ---------------------------------------------------------------- errors

        private FevalParseException UnexpectedTokenError(string expected)
        {
            if (Current.Kind == TokenKind.EndOfFile)
                return new FevalParseException(ErrorCodes.UnexpectedEndOfInput,
                    $"unexpected end of input; expected {expected}", Current.Span);
            if (Current.Kind == TokenKind.ReservedKeyword)
                return ReservedError();
            return new FevalParseException(ErrorCodes.UnexpectedToken,
                $"unexpected '{Current.Text}'; expected {expected}", Current.Span);
        }

        /// <summary>Targeted messages for deliberately unsupported constructs.</summary>
        private FevalParseException ReservedError()
        {
            var word = (string)Current.Value;
            var hint = word switch
            {
                "await" => "await is not supported; call .GetAwaiter().GetResult() or inspect .Status instead",
                "switch" or "case" => "switch is not supported; use if/else chains",
                "do" => "do/while is not supported; use while",
                "try" or "catch" or "finally" or "throw" => "exception handling is not supported in scripts",
                "class" or "struct" or "interface" or "enum" or "namespace" or "delegate" or "record" =>
                    "type declarations are not supported; this is an expression/statement runtime",
                "return" => "return is not supported; the last statement's value is the result",
                "ref" => "ref arguments are not supported (out and out var are)",
                _ => $"'{word}' is not supported",
            };
            return new FevalParseException(ErrorCodes.UnsupportedConstruct, hint, Current.Span);
        }

        // ---------------------------------------------------------------- speculation

        private int Mark() => _position;
        private void Reset(int mark) => _position = mark;
    }
}
