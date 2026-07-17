using Ecs.Feval.Text;

namespace Ecs.Feval.Syntax
{
    /// <summary>Base of the AST. Every node carries its source span.</summary>
    public abstract class SyntaxNode
    {
        public TextSpan Span { get; }

        protected SyntaxNode(TextSpan span)
        {
            Span = span;
        }
    }

    /// <summary>One REPL submission: a sequence of statements; result = last value-producing statement.</summary>
    public sealed class SubmissionSyntax : SyntaxNode
    {
        public System.Collections.Generic.IReadOnlyList<StatementSyntax> Statements { get; }

        public SubmissionSyntax(TextSpan span, System.Collections.Generic.IReadOnlyList<StatementSyntax> statements)
            : base(span)
        {
            Statements = statements;
        }
    }
}
