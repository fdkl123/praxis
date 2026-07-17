using System.Collections.Generic;
using Ecs.Feval.Text;

namespace Ecs.Feval.Syntax
{
    /// <summary>
    /// Type-syntax layer: qualified names, generic argument lists (nested), arrays, nullables.
    /// Also provides the speculative scanners used for the two classic ambiguities
    /// (generic-vs-less-than, cast-vs-grouping).
    /// </summary>
    public sealed partial class Parser
    {
        /// <summary>Parses a type. Throws a positioned error when the input is not a type.</summary>
        private TypeSyntax ParseType()
        {
            var type = ParseNonArrayType();

            while (true)
            {
                if (Current.Kind == TokenKind.Question)
                {
                    var q = Advance();
                    type = new NullableTypeSyntax(TextSpan.Between(type.Span, q.Span), type);
                    continue;
                }
                // Array rank: '[' (',')* ']'
                if (Current.Kind == TokenKind.OpenBracket &&
                    (Peek().Kind == TokenKind.CloseBracket || Peek().Kind == TokenKind.Comma))
                {
                    Advance();
                    var rank = 1;
                    while (TryMatch(TokenKind.Comma))
                        rank++;
                    var close = Expect(TokenKind.CloseBracket, "']'");
                    type = new ArrayTypeSyntax(TextSpan.Between(type.Span, close.Span), type, rank);
                    continue;
                }
                break;
            }
            return type;
        }

        private TypeSyntax ParseNonArrayType()
        {
            if (Current.Kind == TokenKind.PredefinedType)
            {
                var token = Advance();
                return new PredefinedTypeSyntax(token.Span, (System.Type)token.Value);
            }

            if (Current.Kind != TokenKind.Identifier)
                throw UnexpectedTokenError("a type name");

            var first = Advance();
            var segments = new List<string> { (string)first.Value };
            var end = first.Span;

            while (Current.Kind == TokenKind.Dot && Peek().Kind == TokenKind.Identifier)
            {
                Advance();
                var segment = Advance();
                segments.Add((string)segment.Value);
                end = segment.Span;
            }

            IReadOnlyList<TypeSyntax> typeArgs = null;
            if (Current.Kind == TokenKind.LessThan)
            {
                typeArgs = ParseTypeArgumentList(out var closeSpan);
                end = closeSpan;
            }

            return new NameTypeSyntax(TextSpan.Between(first.Span, end), segments, typeArgs);
        }

        /// <summary>Parses '&lt;' type (',' type)* '&gt;'. Assumes Current is '&lt;'.</summary>
        private IReadOnlyList<TypeSyntax> ParseTypeArgumentList(out TextSpan closeSpan)
        {
            Expect(TokenKind.LessThan, "'<'");
            var args = new List<TypeSyntax> { ParseType() };
            while (TryMatch(TokenKind.Comma))
                args.Add(ParseType());
            var close = Expect(TokenKind.GreaterThan, "'>'");
            closeSpan = close.Span;
            return args;
        }

        // ---------------------------------------------------------------- speculative scanners

        /// <summary>
        /// Speculatively scans a type at the current position. On success returns true and
        /// leaves the cursor after the type; on failure restores the cursor and returns false.
        /// </summary>
        private bool TryScanType(out TypeSyntax type)
        {
            var mark = Mark();
            try
            {
                type = ParseType();
                return true;
            }
            catch (Errors.FevalParseException)
            {
                Reset(mark);
                type = null;
                return false;
            }
        }

        /// <summary>
        /// Roslyn-style disambiguation for `ident &lt; ...`: treat as a generic type-argument
        /// list only when it scans as one AND is immediately followed by '('. The cursor is
        /// left after '&gt;' on success (caller consumes '('), restored on failure.
        /// </summary>
        private bool TryScanGenericInvocationTypeArgs(out IReadOnlyList<TypeSyntax> typeArgs)
        {
            var mark = Mark();
            try
            {
                typeArgs = ParseTypeArgumentList(out _);
                if (Current.Kind == TokenKind.OpenParen)
                    return true;
            }
            catch (Errors.FevalParseException)
            {
                // fall through to reset
            }
            Reset(mark);
            typeArgs = null;
            return false;
        }

        /// <summary>
        /// Cast-vs-grouping for '(' already consumed by the caller? No — call with cursor ON '('.
        /// Returns true (cursor after ')') when the parenthesized content is pure type syntax and
        /// the following token can start a cast operand (C# §12.8.16 heuristic). Predefined,
        /// array, and nullable types are always casts.
        /// </summary>
        private bool TryScanCastType(out TypeSyntax type)
        {
            var mark = Mark();
            type = null;

            if (Current.Kind != TokenKind.OpenParen)
                return false;
            Advance();

            TypeSyntax scanned;
            try
            {
                scanned = ParseType();
            }
            catch (Errors.FevalParseException)
            {
                Reset(mark);
                return false;
            }

            if (Current.Kind != TokenKind.CloseParen)
            {
                Reset(mark);
                return false;
            }
            Advance();

            // (T)x where T is predefined/array/nullable is always a cast; a bare/qualified
            // name is only a cast when the next token can begin a unary operand.
            var alwaysCast = !(scanned is NameTypeSyntax);
            if (alwaysCast || CanFollowCast(Current.Kind))
            {
                type = scanned;
                return true;
            }

            Reset(mark);
            return false;
        }

        /// <summary>
        /// C# spec §12.8.16: an ambiguous parenthesized simple/qualified name is a cast only
        /// when followed by an identifier, a literal, or a keyword other than 'is'/'as'.
        /// Notably NOT '(' — so (a)(b) stays an invocation of a.
        /// </summary>
        private static bool CanFollowCast(TokenKind kind)
        {
            switch (kind)
            {
                case TokenKind.Identifier:
                case TokenKind.NumberLiteral:
                case TokenKind.StringLiteral:
                case TokenKind.CharLiteral:
                case TokenKind.InterpolatedString:
                case TokenKind.TrueKeyword:
                case TokenKind.FalseKeyword:
                case TokenKind.NullKeyword:
                case TokenKind.NewKeyword:
                case TokenKind.TypeOfKeyword:
                case TokenKind.NameOfKeyword:
                case TokenKind.DefaultKeyword:
                case TokenKind.PredefinedType:
                    return true;
                default:
                    return false;
            }
        }
    }
}
