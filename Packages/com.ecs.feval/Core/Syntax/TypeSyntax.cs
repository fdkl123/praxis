using System;
using System.Collections.Generic;
using Ecs.Feval.Text;

namespace Ecs.Feval.Syntax
{
    public abstract class TypeSyntax : SyntaxNode
    {
        protected TypeSyntax(TextSpan span) : base(span) { }
    }

    /// <summary>bool/int/string/... keyword type. Carries the CLR type directly.</summary>
    public sealed class PredefinedTypeSyntax : TypeSyntax
    {
        public Type Type { get; }

        public PredefinedTypeSyntax(TextSpan span, Type type) : base(span)
        {
            Type = type;
        }
    }

    /// <summary>
    /// Qualified (dotted) name with optional generic type arguments on the last segment:
    /// System.Collections.Generic.List&lt;int&gt;.
    /// </summary>
    public sealed class NameTypeSyntax : TypeSyntax
    {
        /// <summary>Dotted segments, e.g. ["System","Collections","Generic","List"].</summary>
        public IReadOnlyList<string> Segments { get; }
        public IReadOnlyList<TypeSyntax> TypeArguments { get; }

        public NameTypeSyntax(TextSpan span, IReadOnlyList<string> segments, IReadOnlyList<TypeSyntax> typeArguments)
            : base(span)
        {
            Segments = segments;
            TypeArguments = typeArguments ?? Array.Empty<TypeSyntax>();
        }

        public string DottedName => string.Join(".", Segments);
    }

    public sealed class ArrayTypeSyntax : TypeSyntax
    {
        public TypeSyntax ElementType { get; }
        public int Rank { get; }

        public ArrayTypeSyntax(TextSpan span, TypeSyntax elementType, int rank) : base(span)
        {
            ElementType = elementType;
            Rank = rank;
        }
    }

    public sealed class NullableTypeSyntax : TypeSyntax
    {
        public TypeSyntax ElementType { get; }

        public NullableTypeSyntax(TextSpan span, TypeSyntax elementType) : base(span)
        {
            ElementType = elementType;
        }
    }
}
