using System.Collections.Generic;
using Praxis.Errors;
using Praxis.Text;

namespace Praxis.Syntax
{
    /// <summary>
    /// Expression layer: precedence climbing with the full C# operator table.
    ///
    ///   assignment (right) &lt; ternary (right) &lt; ?? (right) &lt; || &lt; &amp;&amp; &lt; | &lt; ^ &lt; &amp;
    ///   &lt; == != &lt; relational/is/as &lt; shift &lt; additive &lt; multiplicative &lt; unary &lt; postfix
    /// </summary>
    public sealed partial class Parser
    {
        private ExpressionSyntax ParseExpression() => ParseAssignmentExpression();

        // ---------------------------------------------------------------- assignment

        private ExpressionSyntax ParseAssignmentExpression()
        {
            var left = ParseConditionalExpression();

            var op = CurrentAssignmentOperator();
            if (op == null)
                return left;

            if (!(left is IdentifierNameSyntax || left is MemberAccessSyntax || left is ElementAccessSyntax))
                throw new PraxisParseException(ErrorCodes.InvalidAssignmentTarget,
                    "the left side of an assignment must be a variable, member, or indexer", left.Span);

            // consume the operator (two tokens for the merged '>>=')
            if (IsRightShiftEquals()) { Advance(); Advance(); }
            else Advance();

            var right = ParseAssignmentExpression();
            return new AssignmentSyntax(TextSpan.Between(left.Span, right.Span), left, op.Value, right);
        }

        private AssignmentOperator? CurrentAssignmentOperator()
        {
            if (IsRightShiftEquals())
                return AssignmentOperator.RightShift;
            switch (Current.Kind)
            {
                case TokenKind.Equals: return AssignmentOperator.Assign;
                case TokenKind.PlusEquals: return AssignmentOperator.Add;
                case TokenKind.MinusEquals: return AssignmentOperator.Subtract;
                case TokenKind.AsteriskEquals: return AssignmentOperator.Multiply;
                case TokenKind.SlashEquals: return AssignmentOperator.Divide;
                case TokenKind.PercentEquals: return AssignmentOperator.Modulo;
                case TokenKind.AmpersandEquals: return AssignmentOperator.BitwiseAnd;
                case TokenKind.PipeEquals: return AssignmentOperator.BitwiseOr;
                case TokenKind.CaretEquals: return AssignmentOperator.BitwiseXor;
                case TokenKind.LessThanLessThanEquals: return AssignmentOperator.LeftShift;
                case TokenKind.QuestionQuestionEquals: return AssignmentOperator.Coalesce;
                default: return null;
            }
        }

        // ---------------------------------------------------------------- ternary / coalesce

        private ExpressionSyntax ParseConditionalExpression()
        {
            var condition = ParseCoalesceExpression();

            // '?[' is null-conditional indexing (handled in postfix), '?.'/'??' are distinct tokens.
            if (Current.Kind != TokenKind.Question || Peek().Kind == TokenKind.OpenBracket)
                return condition;

            Advance();
            var whenTrue = ParseAssignmentExpression();
            Expect(TokenKind.Colon, "':' of conditional expression");
            var whenFalse = ParseAssignmentExpression();
            return new ConditionalSyntax(TextSpan.Between(condition.Span, whenFalse.Span), condition, whenTrue, whenFalse);
        }

        private ExpressionSyntax ParseCoalesceExpression()
        {
            var left = ParseBinaryExpression(1);
            if (Current.Kind != TokenKind.QuestionQuestion)
                return left;
            var opToken = Advance();
            var right = ParseCoalesceExpression(); // right-associative
            return new BinarySyntax(TextSpan.Between(left.Span, right.Span), BinaryOperator.Coalesce, left, right, opToken.Span);
        }

        // ---------------------------------------------------------------- binary

        private ExpressionSyntax ParseBinaryExpression(int parentPrecedence)
        {
            var left = ParseUnaryExpression();

            while (true)
            {
                // 'is' / 'as' sit at relational precedence but have type operands.
                if (Current.Kind == TokenKind.IsKeyword && 7 >= parentPrecedence)
                {
                    Advance();
                    var type = ParseType();
                    string declaredName = null;
                    var end = type.Span;
                    if (Current.Kind == TokenKind.Identifier)
                    {
                        var nameToken = Advance();
                        declaredName = (string)nameToken.Value;
                        end = nameToken.Span;
                    }
                    left = new IsSyntax(TextSpan.Between(left.Span, end), left, type, declaredName);
                    continue;
                }
                if (Current.Kind == TokenKind.AsKeyword && 7 >= parentPrecedence)
                {
                    Advance();
                    var type = ParseType();
                    left = new AsSyntax(TextSpan.Between(left.Span, type.Span), left, type);
                    continue;
                }

                var (op, precedence, tokenCount) = CurrentBinaryOperator();
                if (op == null || precedence < parentPrecedence)
                    return left;

                var opSpan = tokenCount == 2
                    ? TextSpan.Between(Current.Span, Peek().Span)
                    : Current.Span;
                for (var i = 0; i < tokenCount; i++)
                    Advance();

                var right = ParseBinaryExpression(precedence + 1);
                left = new BinarySyntax(TextSpan.Between(left.Span, right.Span), op.Value, left, right, opSpan);
            }
        }

        private (BinaryOperator? Op, int Precedence, int TokenCount) CurrentBinaryOperator()
        {
            if (IsRightShiftEquals())
                return (null, 0, 0); // '>>=' belongs to the assignment layer
            if (IsRightShift())
                return (BinaryOperator.RightShift, 8, 2);

            switch (Current.Kind)
            {
                case TokenKind.PipePipe: return (BinaryOperator.LogicalOr, 1, 1);
                case TokenKind.AmpersandAmpersand: return (BinaryOperator.LogicalAnd, 2, 1);
                case TokenKind.Pipe: return (BinaryOperator.BitwiseOr, 3, 1);
                case TokenKind.Caret: return (BinaryOperator.BitwiseXor, 4, 1);
                case TokenKind.Ampersand: return (BinaryOperator.BitwiseAnd, 5, 1);
                case TokenKind.EqualsEquals: return (BinaryOperator.Equal, 6, 1);
                case TokenKind.BangEquals: return (BinaryOperator.NotEqual, 6, 1);
                case TokenKind.LessThan: return (BinaryOperator.LessThan, 7, 1);
                case TokenKind.GreaterThan: return (BinaryOperator.GreaterThan, 7, 1);
                case TokenKind.LessThanEquals: return (BinaryOperator.LessThanOrEqual, 7, 1);
                case TokenKind.GreaterThanEquals: return (BinaryOperator.GreaterThanOrEqual, 7, 1);
                case TokenKind.LessThanLessThan: return (BinaryOperator.LeftShift, 8, 1);
                case TokenKind.Plus: return (BinaryOperator.Add, 9, 1);
                case TokenKind.Minus: return (BinaryOperator.Subtract, 9, 1);
                case TokenKind.Asterisk: return (BinaryOperator.Multiply, 10, 1);
                case TokenKind.Slash: return (BinaryOperator.Divide, 10, 1);
                case TokenKind.Percent: return (BinaryOperator.Modulo, 10, 1);
                default: return (null, 0, 0);
            }
        }

        // ---------------------------------------------------------------- unary

        private ExpressionSyntax ParseUnaryExpression()
        {
            switch (Current.Kind)
            {
                case TokenKind.Plus:
                {
                    var op = Advance();
                    var operand = ParseUnaryExpression();
                    return new UnarySyntax(TextSpan.Between(op.Span, operand.Span), UnaryOperator.Plus, operand);
                }
                case TokenKind.Minus:
                {
                    var op = Advance();
                    var operand = ParseUnaryExpression();
                    return new UnarySyntax(TextSpan.Between(op.Span, operand.Span), UnaryOperator.Minus, operand);
                }
                case TokenKind.Bang:
                {
                    var op = Advance();
                    var operand = ParseUnaryExpression();
                    return new UnarySyntax(TextSpan.Between(op.Span, operand.Span), UnaryOperator.LogicalNot, operand);
                }
                case TokenKind.Tilde:
                {
                    var op = Advance();
                    var operand = ParseUnaryExpression();
                    return new UnarySyntax(TextSpan.Between(op.Span, operand.Span), UnaryOperator.BitwiseNot, operand);
                }
                case TokenKind.PlusPlus:
                {
                    var op = Advance();
                    var operand = ParseUnaryExpression();
                    return new UnarySyntax(TextSpan.Between(op.Span, operand.Span), UnaryOperator.PreIncrement, operand);
                }
                case TokenKind.MinusMinus:
                {
                    var op = Advance();
                    var operand = ParseUnaryExpression();
                    return new UnarySyntax(TextSpan.Between(op.Span, operand.Span), UnaryOperator.PreDecrement, operand);
                }
                case TokenKind.Backquote:
                {
                    var op = Advance();
                    var operand = ParseUnaryExpression();
                    return new DumpSyntax(TextSpan.Between(op.Span, operand.Span), operand);
                }
                case TokenKind.OpenParen when TryScanCastType(out var castType):
                {
                    var operand = ParseUnaryExpression();
                    return new CastSyntax(TextSpan.Between(castType.Span, operand.Span), castType, operand);
                }
                default:
                    return ParsePostfixExpression();
            }
        }

        // ---------------------------------------------------------------- postfix

        private ExpressionSyntax ParsePostfixExpression()
        {
            var expr = ParsePrimaryExpression();

            while (true)
            {
                switch (Current.Kind)
                {
                    case TokenKind.Dot:
                    case TokenKind.QuestionDot:
                    {
                        var isNullConditional = Current.Kind == TokenKind.QuestionDot;
                        Advance();
                        var nameToken = Expect(TokenKind.Identifier, "a member name");
                        expr = new MemberAccessSyntax(
                            TextSpan.Between(expr.Span, nameToken.Span),
                            expr, (string)nameToken.Value, nameToken.Span, isNullConditional);
                        continue;
                    }
                    case TokenKind.LessThan when expr is IdentifierNameSyntax || expr is MemberAccessSyntax:
                    {
                        // Generic invocation vs less-than: only a type-arg list followed by '('.
                        if (TryScanGenericInvocationTypeArgs(out var typeArgs))
                        {
                            Expect(TokenKind.OpenParen, "'('");
                            var arguments = ParseArgumentList();
                            var close = Expect(TokenKind.CloseParen, "')'");
                            expr = new InvocationSyntax(TextSpan.Between(expr.Span, close.Span), expr, typeArgs, arguments);
                            continue;
                        }
                        return expr; // plain less-than; let the binary layer handle it
                    }
                    case TokenKind.OpenParen:
                    {
                        Advance();
                        var arguments = ParseArgumentList();
                        var close = Expect(TokenKind.CloseParen, "')'");
                        expr = new InvocationSyntax(TextSpan.Between(expr.Span, close.Span), expr, null, arguments);
                        continue;
                    }
                    case TokenKind.OpenBracket:
                    {
                        Advance();
                        var arguments = ParseArgumentList();
                        var close = Expect(TokenKind.CloseBracket, "']'");
                        expr = new ElementAccessSyntax(TextSpan.Between(expr.Span, close.Span), expr, arguments, isNullConditional: false);
                        continue;
                    }
                    case TokenKind.Question when Peek().Kind == TokenKind.OpenBracket:
                    {
                        Advance();
                        Advance();
                        var arguments = ParseArgumentList();
                        var close = Expect(TokenKind.CloseBracket, "']'");
                        expr = new ElementAccessSyntax(TextSpan.Between(expr.Span, close.Span), expr, arguments, isNullConditional: true);
                        continue;
                    }
                    case TokenKind.PlusPlus:
                    {
                        var op = Advance();
                        expr = new UnarySyntax(TextSpan.Between(expr.Span, op.Span), UnaryOperator.PostIncrement, expr);
                        continue;
                    }
                    case TokenKind.MinusMinus:
                    {
                        var op = Advance();
                        expr = new UnarySyntax(TextSpan.Between(expr.Span, op.Span), UnaryOperator.PostDecrement, expr);
                        continue;
                    }
                    default:
                        return expr;
                }
            }
        }

        private List<ArgumentSyntax> ParseArgumentList()
        {
            var arguments = new List<ArgumentSyntax>();
            if (Current.Kind == TokenKind.CloseParen || Current.Kind == TokenKind.CloseBracket)
                return arguments;

            do
            {
                arguments.Add(ParseArgument());
            } while (TryMatch(TokenKind.Comma));
            return arguments;
        }

        private ArgumentSyntax ParseArgument()
        {
            // named argument: ident ':' expr
            if (Current.Kind == TokenKind.Identifier && Peek().Kind == TokenKind.Colon)
            {
                var nameToken = Advance();
                Advance(); // ':'
                var value = ParseExpression();
                return new ArgumentSyntax(TextSpan.Between(nameToken.Span, value.Span), value,
                    ArgumentPassMode.Value, name: (string)nameToken.Value);
            }

            if (Current.Kind == TokenKind.OutKeyword)
            {
                var outToken = Advance();
                if (Current.Kind == TokenKind.VarKeyword)
                {
                    Advance();
                    var nameToken = Expect(TokenKind.Identifier, "a variable name after 'out var'");
                    return new ArgumentSyntax(TextSpan.Between(outToken.Span, nameToken.Span),
                        null, ArgumentPassMode.OutVar, outVarName: (string)nameToken.Value);
                }
                var target = ParseExpression();
                return new ArgumentSyntax(TextSpan.Between(outToken.Span, target.Span), target, ArgumentPassMode.Out);
            }

            var expr = ParseExpression();
            return new ArgumentSyntax(expr.Span, expr);
        }

        // ---------------------------------------------------------------- primary

        private ExpressionSyntax ParsePrimaryExpression()
        {
            switch (Current.Kind)
            {
                case TokenKind.NumberLiteral:
                case TokenKind.StringLiteral:
                case TokenKind.CharLiteral:
                {
                    var token = Advance();
                    return new LiteralSyntax(token.Span, token.Value);
                }
                case TokenKind.TrueKeyword: return new LiteralSyntax(Advance().Span, true);
                case TokenKind.FalseKeyword: return new LiteralSyntax(Advance().Span, false);
                case TokenKind.NullKeyword: return new LiteralSyntax(Advance().Span, null);

                case TokenKind.InterpolatedString:
                    return ParseInterpolatedString();

                case TokenKind.Identifier:
                {
                    // simple lambda: x => body
                    if (Peek().Kind == TokenKind.Arrow)
                        return ParseLambda();
                    var token = Advance();
                    return new IdentifierNameSyntax(token.Span, (string)token.Value);
                }

                case TokenKind.PredefinedType:
                {
                    var token = Advance();
                    return new PredefinedTypeExpressionSyntax(token.Span, (System.Type)token.Value);
                }

                case TokenKind.OpenParen:
                {
                    if (TryScanParenthesizedLambda(out var lambda))
                        return lambda;
                    // cast is handled at the unary level; here '(' is grouping or a tuple
                    var open = Advance();
                    var inner = ParseExpression();
                    if (Current.Kind == TokenKind.Comma)
                    {
                        var elements = new List<ExpressionSyntax> { inner };
                        while (TryMatch(TokenKind.Comma))
                            elements.Add(ParseExpression());
                        var tupleClose = Expect(TokenKind.CloseParen, "')'");
                        return new TupleSyntax(TextSpan.Between(open.Span, tupleClose.Span), elements);
                    }
                    var close = Expect(TokenKind.CloseParen, "')'");
                    return new ParenthesizedSyntax(TextSpan.Between(open.Span, close.Span), inner);
                }

                case TokenKind.NewKeyword:
                    return ParseNewExpression();

                case TokenKind.TypeOfKeyword:
                {
                    var keyword = Advance();
                    Expect(TokenKind.OpenParen, "'('");
                    var type = ParseType();
                    var close = Expect(TokenKind.CloseParen, "')'");
                    return new TypeOfSyntax(TextSpan.Between(keyword.Span, close.Span), type);
                }
                case TokenKind.NameOfKeyword:
                {
                    var keyword = Advance();
                    Expect(TokenKind.OpenParen, "'('");
                    var expr = ParseExpression();
                    var close = Expect(TokenKind.CloseParen, "')'");
                    return new NameOfSyntax(TextSpan.Between(keyword.Span, close.Span), expr);
                }
                case TokenKind.DefaultKeyword:
                {
                    var keyword = Advance();
                    Expect(TokenKind.OpenParen, "'(' (default requires an explicit type: default(T))");
                    var type = ParseType();
                    var close = Expect(TokenKind.CloseParen, "')'");
                    return new DefaultSyntax(TextSpan.Between(keyword.Span, close.Span), type);
                }

                default:
                    throw UnexpectedTokenError("an expression");
            }
        }

        private ExpressionSyntax ParseLambda()
        {
            var nameToken = Expect(TokenKind.Identifier, "a lambda parameter");
            Expect(TokenKind.Arrow, "'=>'");
            var body = ParseExpression();
            return new LambdaSyntax(TextSpan.Between(nameToken.Span, body.Span),
                new List<string> { (string)nameToken.Value }, body);
        }

        /// <summary>Speculative: '(' [ident (',' ident)*] ')' '=&gt;' — a parenthesized lambda.</summary>
        private bool TryScanParenthesizedLambda(out ExpressionSyntax lambda)
        {
            lambda = null;
            var mark = Mark();
            var open = Advance(); // '('

            var parameters = new List<string>();
            if (Current.Kind == TokenKind.Identifier)
            {
                parameters.Add((string)Advance().Value);
                while (Current.Kind == TokenKind.Comma && Peek().Kind == TokenKind.Identifier)
                {
                    Advance();
                    parameters.Add((string)Advance().Value);
                }
            }

            if (Current.Kind != TokenKind.CloseParen || Peek().Kind != TokenKind.Arrow)
            {
                Reset(mark);
                return false;
            }
            Advance(); // ')'
            Advance(); // '=>'
            var body = ParseExpression();
            lambda = new LambdaSyntax(TextSpan.Between(open.Span, body.Span), parameters, body);
            return true;
        }

        private ExpressionSyntax ParseInterpolatedString()
        {
            var token = Advance();
            var data = (InterpolatedStringData)token.Value;
            var parts = new List<InterpolatedStringSyntax.Part>();

            foreach (var part in data.Parts)
            {
                if (part.Text != null)
                {
                    parts.Add(new InterpolatedStringSyntax.Part { Text = part.Text });
                    continue;
                }

                var expr = ParseEmbeddedExpression(part.ExpressionSpan);
                ExpressionSyntax alignment = null;
                if (part.HasAlignment)
                    alignment = ParseEmbeddedExpression(part.AlignmentSpan);
                parts.Add(new InterpolatedStringSyntax.Part
                {
                    Expression = expr,
                    Alignment = alignment,
                    Format = part.Format,
                });
            }
            return new InterpolatedStringSyntax(token.Span, parts);
        }

        /// <summary>
        /// Parses an interpolation sub-expression at its original span. Tokens are re-lexed
        /// from the substring and their spans shifted back to absolute positions, so error
        /// carets still point into the real source line.
        /// </summary>
        private ExpressionSyntax ParseEmbeddedExpression(TextSpan span)
        {
            var subText = _source.Substring(span);
            var subTokens = Lexer.Tokenize(new SourceText(subText));
            var shifted = new List<Token>(subTokens.Count);
            foreach (var t in subTokens)
                shifted.Add(new Token(t.Kind, new TextSpan(t.Span.Start + span.Start, t.Span.Length), t.Text, t.Value));

            var subParser = new Parser(_source, shifted);
            var expr = subParser.ParseExpression();
            subParser.ExpectEndOfInput();
            return expr;
        }

        // ---------------------------------------------------------------- new

        private ExpressionSyntax ParseNewExpression()
        {
            var keyword = Advance();

            // new[] { ... } — implicitly typed array
            if (Current.Kind == TokenKind.OpenBracket && Peek().Kind == TokenKind.CloseBracket)
            {
                Advance();
                Advance();
                var elements = ParseArrayInitializer(out var closeSpan);
                return new ArrayCreationSyntax(TextSpan.Between(keyword.Span, closeSpan), null, null, elements);
            }

            var type = ParseNonArrayType();
            while (Current.Kind == TokenKind.Question)
            {
                var q = Advance();
                type = new NullableTypeSyntax(TextSpan.Between(type.Span, q.Span), type);
            }

            // new T[...]
            if (Current.Kind == TokenKind.OpenBracket)
            {
                Advance();
                if (TryMatch(TokenKind.CloseBracket, out var closeBracket))
                {
                    // new T[] { ... }
                    var elements = ParseArrayInitializer(out var closeSpan);
                    return new ArrayCreationSyntax(TextSpan.Between(keyword.Span, closeSpan), type, null, elements);
                }

                var length = ParseExpression();
                var close = Expect(TokenKind.CloseBracket, "']'");
                IReadOnlyList<ExpressionSyntax> initializer = null;
                var end = close.Span;
                if (Current.Kind == TokenKind.OpenBrace)
                {
                    initializer = ParseArrayInitializer(out var initClose);
                    end = initClose;
                }
                return new ArrayCreationSyntax(TextSpan.Between(keyword.Span, end), type, length, initializer);
            }

            // new T(args) { init } / new T { init }
            List<ArgumentSyntax> arguments = null;
            var endSpan = type.Span;
            if (TryMatch(TokenKind.OpenParen))
            {
                arguments = ParseArgumentList();
                var close = Expect(TokenKind.CloseParen, "')'");
                endSpan = close.Span;
            }

            InitializerSyntax initializerSyntax = null;
            if (Current.Kind == TokenKind.OpenBrace)
            {
                initializerSyntax = ParseObjectOrCollectionInitializer();
                endSpan = initializerSyntax.Span;
            }

            if (arguments == null && initializerSyntax == null)
                throw UnexpectedTokenError("'(' or '{' after the type in a new-expression");

            return new ObjectCreationSyntax(TextSpan.Between(keyword.Span, endSpan),
                type, arguments ?? new List<ArgumentSyntax>(), initializerSyntax);
        }

        private IReadOnlyList<ExpressionSyntax> ParseArrayInitializer(out TextSpan closeSpan)
        {
            Expect(TokenKind.OpenBrace, "'{'");
            var elements = new List<ExpressionSyntax>();
            if (Current.Kind != TokenKind.CloseBrace)
            {
                do
                {
                    if (Current.Kind == TokenKind.CloseBrace) break; // trailing comma
                    elements.Add(ParseExpression());
                } while (TryMatch(TokenKind.Comma));
            }
            var close = Expect(TokenKind.CloseBrace, "'}'");
            closeSpan = close.Span;
            return elements;
        }

        private InitializerSyntax ParseObjectOrCollectionInitializer()
        {
            var open = Expect(TokenKind.OpenBrace, "'{'");
            var entries = new List<InitializerSyntax.Entry>();
            InitializerSyntax.InitializerKind? kind = null;

            if (Current.Kind != TokenKind.CloseBrace)
            {
                do
                {
                    if (Current.Kind == TokenKind.CloseBrace) break; // trailing comma

                    if (Current.Kind == TokenKind.Identifier && Peek().Kind == TokenKind.Equals)
                    {
                        var member = Advance();
                        Advance(); // '='
                        var value = ParseExpression();
                        SetKind(InitializerSyntax.InitializerKind.Object, member.Span);
                        entries.Add(new InitializerSyntax.Entry { MemberName = (string)member.Value, Value = value });
                    }
                    else if (Current.Kind == TokenKind.OpenBrace)
                    {
                        // multi-value element `{ k, v }` → Add(k, v) (dictionary / multi-arg Add)
                        var elements = ParseArrayInitializer(out var elemClose);
                        SetKind(InitializerSyntax.InitializerKind.Collection, elemClose);
                        entries.Add(new InitializerSyntax.Entry { Elements = elements });
                    }
                    else
                    {
                        var value = ParseExpression();
                        SetKind(InitializerSyntax.InitializerKind.Collection, value.Span);
                        entries.Add(new InitializerSyntax.Entry { Value = value });
                    }
                } while (TryMatch(TokenKind.Comma));
            }

            var close = Expect(TokenKind.CloseBrace, "'}'");
            return new InitializerSyntax(TextSpan.Between(open.Span, close.Span),
                kind ?? InitializerSyntax.InitializerKind.Collection, entries);

            void SetKind(InitializerSyntax.InitializerKind entryKind, TextSpan span)
            {
                if (kind == null) kind = entryKind;
                else if (kind != entryKind)
                    throw new PraxisParseException(ErrorCodes.UnexpectedToken,
                        "cannot mix object-initializer entries (Name = value) with collection elements", span);
            }
        }
    }
}
