using System.Collections.Generic;
using System.Text;
using Ecs.Feval.Errors;
using Ecs.Feval.Text;

namespace Ecs.Feval.Syntax
{
    /// <summary>
    /// Statement layer: submissions, declarations, using directives, blocks, and control flow.
    /// Keeps control-flow growth out of the expression layer.
    /// </summary>
    public sealed partial class Parser
    {
        private SubmissionSyntax ParseSubmission()
        {
            var statements = new List<StatementSyntax>();
            var start = Current.Span;

            while (Current.Kind != TokenKind.EndOfFile)
            {
                if (TryMatch(TokenKind.Semicolon))
                    continue;
                statements.Add(ParseTerminatedStatement());
            }

            var span = statements.Count > 0
                ? TextSpan.Between(statements[0].Span, statements[statements.Count - 1].Span)
                : start;
            return new SubmissionSyntax(span, statements);
        }

        /// <summary>
        /// Parses a statement and, like C#, lets simple statements own their trailing ';'
        /// (so `if (a) b; else c` attaches the ';' to the embedded statement). A simple
        /// statement not followed by ';', '}', or end of input is a hard error.
        /// </summary>
        private StatementSyntax ParseTerminatedStatement()
        {
            var statement = ParseStatement();

            var isBlockShaped = statement is BlockSyntax || statement is IfSyntax ||
                                statement is WhileSyntax || statement is ForSyntax ||
                                statement is ForEachSyntax;
            if (!isBlockShaped)
            {
                if (TryMatch(TokenKind.Semicolon))
                    return statement;
                if (Current.Kind != TokenKind.EndOfFile && Current.Kind != TokenKind.CloseBrace)
                    throw new FevalParseException(ErrorCodes.TrailingTokens,
                        $"unexpected '{Current.Text}' after statement; use ';' to separate statements", Current.Span);
            }
            return statement;
        }

        private StatementSyntax ParseStatement()
        {
            switch (Current.Kind)
            {
                case TokenKind.OpenBrace: return ParseBlock();
                case TokenKind.IfKeyword: return ParseIf();
                case TokenKind.WhileKeyword: return ParseWhile();
                case TokenKind.ForKeyword: return ParseFor();
                case TokenKind.ForEachKeyword: return ParseForEach();
                case TokenKind.BreakKeyword:
                {
                    var token = Advance();
                    return new BreakSyntax(token.Span);
                }
                case TokenKind.ContinueKeyword:
                {
                    var token = Advance();
                    return new ContinueSyntax(token.Span);
                }
                case TokenKind.UsingKeyword: return ParseUsingDirective();
                case TokenKind.VarKeyword: return ParseVarDeclaration();
                case TokenKind.ReservedKeyword: throw ReservedError();
                default:
                {
                    if (TryParseTypedDeclaration(out var declaration))
                        return declaration;
                    var expr = ParseExpression();
                    return new ExpressionStatementSyntax(expr.Span, expr);
                }
            }
        }

        private BlockSyntax ParseBlock()
        {
            var open = Expect(TokenKind.OpenBrace, "'{'");
            var statements = new List<StatementSyntax>();
            while (Current.Kind != TokenKind.CloseBrace && Current.Kind != TokenKind.EndOfFile)
            {
                if (TryMatch(TokenKind.Semicolon))
                    continue;
                statements.Add(ParseTerminatedStatement());
            }
            var close = Expect(TokenKind.CloseBrace, "'}'");
            return new BlockSyntax(TextSpan.Between(open.Span, close.Span), statements);
        }

        private IfSyntax ParseIf()
        {
            var keyword = Advance();
            Expect(TokenKind.OpenParen, "'('");
            var condition = ParseExpression();
            Expect(TokenKind.CloseParen, "')'");
            var then = ParseTerminatedStatement();
            StatementSyntax @else = null;
            if (TryMatch(TokenKind.ElseKeyword))
                @else = ParseTerminatedStatement();
            var end = @else?.Span ?? then.Span;
            return new IfSyntax(TextSpan.Between(keyword.Span, end), condition, then, @else);
        }

        private WhileSyntax ParseWhile()
        {
            var keyword = Advance();
            Expect(TokenKind.OpenParen, "'('");
            var condition = ParseExpression();
            Expect(TokenKind.CloseParen, "')'");
            var body = ParseTerminatedStatement();
            return new WhileSyntax(TextSpan.Between(keyword.Span, body.Span), condition, body);
        }

        private ForSyntax ParseFor()
        {
            var keyword = Advance();
            Expect(TokenKind.OpenParen, "'('");

            StatementSyntax initializer = null;
            if (Current.Kind != TokenKind.Semicolon)
            {
                if (Current.Kind == TokenKind.VarKeyword)
                    initializer = ParseVarDeclaration();
                else if (TryParseTypedDeclaration(out var typed))
                    initializer = typed;
                else
                {
                    var initExpr = ParseExpression();
                    initializer = new ExpressionStatementSyntax(initExpr.Span, initExpr);
                }
            }
            Expect(TokenKind.Semicolon, "';' after for-initializer");

            ExpressionSyntax condition = null;
            if (Current.Kind != TokenKind.Semicolon)
                condition = ParseExpression();
            Expect(TokenKind.Semicolon, "';' after for-condition");

            var incrementors = new List<ExpressionSyntax>();
            if (Current.Kind != TokenKind.CloseParen)
            {
                do
                {
                    incrementors.Add(ParseExpression());
                } while (TryMatch(TokenKind.Comma));
            }
            Expect(TokenKind.CloseParen, "')'");

            var body = ParseTerminatedStatement();
            return new ForSyntax(TextSpan.Between(keyword.Span, body.Span), initializer, condition, incrementors, body);
        }

        private ForEachSyntax ParseForEach()
        {
            var keyword = Advance();
            Expect(TokenKind.OpenParen, "'('");

            // 'var x' or 'T x' — the type is currently unused (runtime-typed iteration).
            if (Current.Kind == TokenKind.VarKeyword)
                Advance();
            else if (!TryScanForEachType())
                throw UnexpectedTokenError("'var' or a type in foreach");

            var nameToken = Expect(TokenKind.Identifier, "the foreach variable name");
            Expect(TokenKind.InKeyword, "'in'");
            var collection = ParseExpression();
            Expect(TokenKind.CloseParen, "')'");
            var body = ParseTerminatedStatement();
            return new ForEachSyntax(TextSpan.Between(keyword.Span, body.Span),
                (string)nameToken.Value, collection, body);
        }

        /// <summary>Scans 'T' in `foreach (T x in ...)`; leaves cursor on the variable name.</summary>
        private bool TryScanForEachType()
        {
            var mark = Mark();
            if (!TryScanType(out _))
                return false;
            if (Current.Kind == TokenKind.Identifier && Peek().Kind == TokenKind.InKeyword)
                return true;
            Reset(mark);
            return false;
        }

        private StatementSyntax ParseUsingDirective()
        {
            var keyword = Advance();

            if (Current.Kind == TokenKind.OpenParen)
                throw new FevalParseException(ErrorCodes.UnsupportedConstruct,
                    "using-statements are not supported; only 'using Some.Namespace' directives", keyword.Span);

            var sb = new StringBuilder();
            var nameToken = Expect(TokenKind.Identifier, "a namespace name");
            sb.Append((string)nameToken.Value);
            var end = nameToken.Span;
            while (TryMatch(TokenKind.Dot))
            {
                var segment = Expect(TokenKind.Identifier, "a namespace segment");
                sb.Append('.').Append((string)segment.Value);
                end = segment.Span;
            }
            return new UsingDirectiveSyntax(TextSpan.Between(keyword.Span, end), sb.ToString());
        }

        private VariableDeclarationSyntax ParseVarDeclaration()
        {
            var keyword = Advance(); // 'var'
            var nameToken = Expect(TokenKind.Identifier, "a variable name");

            ExpressionSyntax initializer = null;
            var end = nameToken.Span;
            if (TryMatch(TokenKind.Equals))
            {
                initializer = ParseExpression();
                end = initializer.Span;
            }
            return new VariableDeclarationSyntax(TextSpan.Between(keyword.Span, end),
                (string)nameToken.Value, null, initializer);
        }

        /// <summary>
        /// Speculative typed declaration: `T name = expr` / `T name`. Only committed when a
        /// scanned type is followed by an identifier and then '=', ';', or end of input —
        /// everything else stays an expression.
        /// </summary>
        private bool TryParseTypedDeclaration(out VariableDeclarationSyntax declaration)
        {
            declaration = null;
            if (Current.Kind != TokenKind.Identifier && Current.Kind != TokenKind.PredefinedType)
                return false;

            var mark = Mark();
            if (!TryScanType(out var type))
                return false;

            if (Current.Kind != TokenKind.Identifier ||
                (Peek().Kind != TokenKind.Equals && Peek().Kind != TokenKind.Semicolon && Peek().Kind != TokenKind.EndOfFile))
            {
                Reset(mark);
                return false;
            }

            var nameToken = Advance();
            ExpressionSyntax initializer = null;
            var end = nameToken.Span;
            if (TryMatch(TokenKind.Equals))
            {
                initializer = ParseExpression();
                end = initializer.Span;
            }
            declaration = new VariableDeclarationSyntax(TextSpan.Between(type.Span, end),
                (string)nameToken.Value, type, initializer);
            return true;
        }
    }
}
