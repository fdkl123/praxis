using System.Collections.Generic;
using Ecs.Feval.Text;

namespace Ecs.Feval.Syntax
{
    public abstract class StatementSyntax : SyntaxNode
    {
        protected StatementSyntax(TextSpan span) : base(span) { }
    }

    /// <summary>using Some.Namespace</summary>
    public sealed class UsingDirectiveSyntax : StatementSyntax
    {
        public string Namespace { get; }

        public UsingDirectiveSyntax(TextSpan span, string ns) : base(span)
        {
            Namespace = ns;
        }
    }

    /// <summary>var x = expr / T x = expr / var x;</summary>
    public sealed class VariableDeclarationSyntax : StatementSyntax
    {
        public string Name { get; }
        /// <summary>Declared type; null for `var`.</summary>
        public TypeSyntax Type { get; }
        /// <summary>Initializer; may be null (`var x;`).</summary>
        public ExpressionSyntax Initializer { get; }

        public VariableDeclarationSyntax(TextSpan span, string name, TypeSyntax type, ExpressionSyntax initializer)
            : base(span)
        {
            Name = name;
            Type = type;
            Initializer = initializer;
        }
    }

    public sealed class ExpressionStatementSyntax : StatementSyntax
    {
        public ExpressionSyntax Expression { get; }

        public ExpressionStatementSyntax(TextSpan span, ExpressionSyntax expression) : base(span)
        {
            Expression = expression;
        }
    }

    public sealed class BlockSyntax : StatementSyntax
    {
        public IReadOnlyList<StatementSyntax> Statements { get; }

        public BlockSyntax(TextSpan span, IReadOnlyList<StatementSyntax> statements) : base(span)
        {
            Statements = statements;
        }
    }

    public sealed class IfSyntax : StatementSyntax
    {
        public ExpressionSyntax Condition { get; }
        public StatementSyntax Then { get; }
        /// <summary>May be null.</summary>
        public StatementSyntax Else { get; }

        public IfSyntax(TextSpan span, ExpressionSyntax condition, StatementSyntax then, StatementSyntax @else)
            : base(span)
        {
            Condition = condition;
            Then = then;
            Else = @else;
        }
    }

    public sealed class WhileSyntax : StatementSyntax
    {
        public ExpressionSyntax Condition { get; }
        public StatementSyntax Body { get; }

        public WhileSyntax(TextSpan span, ExpressionSyntax condition, StatementSyntax body) : base(span)
        {
            Condition = condition;
            Body = body;
        }
    }

    public sealed class ForSyntax : StatementSyntax
    {
        /// <summary>Declaration or expression statement; may be null.</summary>
        public StatementSyntax Initializer { get; }
        /// <summary>May be null (infinite loop guard still applies).</summary>
        public ExpressionSyntax Condition { get; }
        /// <summary>May be empty.</summary>
        public IReadOnlyList<ExpressionSyntax> Incrementors { get; }
        public StatementSyntax Body { get; }

        public ForSyntax(TextSpan span, StatementSyntax initializer, ExpressionSyntax condition,
            IReadOnlyList<ExpressionSyntax> incrementors, StatementSyntax body)
            : base(span)
        {
            Initializer = initializer;
            Condition = condition;
            Incrementors = incrementors;
            Body = body;
        }
    }

    public sealed class ForEachSyntax : StatementSyntax
    {
        public string VariableName { get; }
        public ExpressionSyntax Collection { get; }
        public StatementSyntax Body { get; }

        public ForEachSyntax(TextSpan span, string variableName, ExpressionSyntax collection, StatementSyntax body)
            : base(span)
        {
            VariableName = variableName;
            Collection = collection;
            Body = body;
        }
    }

    public sealed class BreakSyntax : StatementSyntax
    {
        public BreakSyntax(TextSpan span) : base(span) { }
    }

    public sealed class ContinueSyntax : StatementSyntax
    {
        public ContinueSyntax(TextSpan span) : base(span) { }
    }
}
