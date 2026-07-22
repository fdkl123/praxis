using System;
using System.Collections.Generic;
using Praxis.Text;

namespace Praxis.Syntax
{
    public abstract class ExpressionSyntax : SyntaxNode
    {
        protected ExpressionSyntax(TextSpan span) : base(span) { }
    }

    /// <summary>Literal constant: number/string/char/bool/null. Value is the boxed CLR value (null for null).</summary>
    public sealed class LiteralSyntax : ExpressionSyntax
    {
        public object Value { get; }

        public LiteralSyntax(TextSpan span, object value) : base(span)
        {
            Value = value;
        }
    }

    public sealed class InterpolatedStringSyntax : ExpressionSyntax
    {
        public sealed class Part
        {
            /// <summary>Literal text; null for interpolation parts.</summary>
            public string Text;
            public ExpressionSyntax Expression;
            public ExpressionSyntax Alignment;
            public string Format;
        }

        public IReadOnlyList<Part> Parts { get; }

        public InterpolatedStringSyntax(TextSpan span, IReadOnlyList<Part> parts) : base(span)
        {
            Parts = parts;
        }
    }

    public sealed class IdentifierNameSyntax : ExpressionSyntax
    {
        public string Name { get; }

        public IdentifierNameSyntax(TextSpan span, string name) : base(span)
        {
            Name = name;
        }
    }

    /// <summary>A predefined type keyword used as an expression head: int.Parse(...), string.Join(...).</summary>
    public sealed class PredefinedTypeExpressionSyntax : ExpressionSyntax
    {
        public Type Type { get; }

        public PredefinedTypeExpressionSyntax(TextSpan span, Type type) : base(span)
        {
            Type = type;
        }
    }

    /// <summary>target.name / target?.name</summary>
    public sealed class MemberAccessSyntax : ExpressionSyntax
    {
        public ExpressionSyntax Target { get; }
        public string Name { get; }
        public bool IsNullConditional { get; }
        /// <summary>Span of just the member name (for precise errors).</summary>
        public TextSpan NameSpan { get; }

        public MemberAccessSyntax(TextSpan span, ExpressionSyntax target, string name, TextSpan nameSpan, bool isNullConditional)
            : base(span)
        {
            Target = target;
            Name = name;
            NameSpan = nameSpan;
            IsNullConditional = isNullConditional;
        }
    }

    public enum ArgumentPassMode
    {
        Value,
        Out,
        OutVar,
    }

    public sealed class ArgumentSyntax : SyntaxNode
    {
        public ExpressionSyntax Expression { get; }
        public ArgumentPassMode PassMode { get; }
        /// <summary>Variable name for `out var x`; null otherwise.</summary>
        public string OutVarName { get; }
        /// <summary>Named argument name (f(name: v)); null for positional.</summary>
        public string Name { get; }

        public ArgumentSyntax(TextSpan span, ExpressionSyntax expression, ArgumentPassMode passMode = ArgumentPassMode.Value,
            string outVarName = null, string name = null)
            : base(span)
        {
            Expression = expression;
            PassMode = passMode;
            OutVarName = outVarName;
            Name = name;
        }
    }

    /// <summary>target(args) — target may be a member access or identifier; TypeArguments for f&lt;T&gt;(...)</summary>
    public sealed class InvocationSyntax : ExpressionSyntax
    {
        public ExpressionSyntax Target { get; }
        public IReadOnlyList<TypeSyntax> TypeArguments { get; }
        public IReadOnlyList<ArgumentSyntax> Arguments { get; }

        public InvocationSyntax(TextSpan span, ExpressionSyntax target,
            IReadOnlyList<TypeSyntax> typeArguments, IReadOnlyList<ArgumentSyntax> arguments)
            : base(span)
        {
            Target = target;
            TypeArguments = typeArguments ?? Array.Empty<TypeSyntax>();
            Arguments = arguments;
        }
    }

    /// <summary>target[args] / target?[args]</summary>
    public sealed class ElementAccessSyntax : ExpressionSyntax
    {
        public ExpressionSyntax Target { get; }
        public IReadOnlyList<ArgumentSyntax> Arguments { get; }
        public bool IsNullConditional { get; }

        public ElementAccessSyntax(TextSpan span, ExpressionSyntax target,
            IReadOnlyList<ArgumentSyntax> arguments, bool isNullConditional)
            : base(span)
        {
            Target = target;
            Arguments = arguments;
            IsNullConditional = isNullConditional;
        }
    }

    public enum UnaryOperator
    {
        Plus,
        Minus,
        LogicalNot,
        BitwiseNot,
        PreIncrement,
        PreDecrement,
        PostIncrement,
        PostDecrement,
    }

    public sealed class UnarySyntax : ExpressionSyntax
    {
        public UnaryOperator Operator { get; }
        public ExpressionSyntax Operand { get; }

        public UnarySyntax(TextSpan span, UnaryOperator op, ExpressionSyntax operand) : base(span)
        {
            Operator = op;
            Operand = operand;
        }
    }

    public enum BinaryOperator
    {
        Add, Subtract, Multiply, Divide, Modulo,
        Equal, NotEqual, LessThan, GreaterThan, LessThanOrEqual, GreaterThanOrEqual,
        LogicalAnd, LogicalOr,
        BitwiseAnd, BitwiseOr, BitwiseXor,
        LeftShift, RightShift,
        Coalesce,
    }

    public sealed class BinarySyntax : ExpressionSyntax
    {
        public BinaryOperator Operator { get; }
        public ExpressionSyntax Left { get; }
        public ExpressionSyntax Right { get; }
        /// <summary>Span of the operator token(s), for precise errors.</summary>
        public TextSpan OperatorSpan { get; }

        public BinarySyntax(TextSpan span, BinaryOperator op, ExpressionSyntax left, ExpressionSyntax right, TextSpan operatorSpan)
            : base(span)
        {
            Operator = op;
            Left = left;
            Right = right;
            OperatorSpan = operatorSpan;
        }
    }

    public sealed class ConditionalSyntax : ExpressionSyntax
    {
        public ExpressionSyntax Condition { get; }
        public ExpressionSyntax WhenTrue { get; }
        public ExpressionSyntax WhenFalse { get; }

        public ConditionalSyntax(TextSpan span, ExpressionSyntax condition, ExpressionSyntax whenTrue, ExpressionSyntax whenFalse)
            : base(span)
        {
            Condition = condition;
            WhenTrue = whenTrue;
            WhenFalse = whenFalse;
        }
    }

    public enum AssignmentOperator
    {
        Assign,
        Add, Subtract, Multiply, Divide, Modulo,
        BitwiseAnd, BitwiseOr, BitwiseXor,
        LeftShift, RightShift,
        Coalesce,
    }

    public sealed class AssignmentSyntax : ExpressionSyntax
    {
        public ExpressionSyntax Target { get; }
        public AssignmentOperator Operator { get; }
        public ExpressionSyntax Value { get; }

        public AssignmentSyntax(TextSpan span, ExpressionSyntax target, AssignmentOperator op, ExpressionSyntax value)
            : base(span)
        {
            Target = target;
            Operator = op;
            Value = value;
        }
    }

    public sealed class CastSyntax : ExpressionSyntax
    {
        public TypeSyntax Type { get; }
        public ExpressionSyntax Expression { get; }

        public CastSyntax(TextSpan span, TypeSyntax type, ExpressionSyntax expression) : base(span)
        {
            Type = type;
            Expression = expression;
        }
    }

    public sealed class TypeOfSyntax : ExpressionSyntax
    {
        public TypeSyntax Type { get; }

        public TypeOfSyntax(TextSpan span, TypeSyntax type) : base(span)
        {
            Type = type;
        }
    }

    public sealed class NameOfSyntax : ExpressionSyntax
    {
        public ExpressionSyntax Expression { get; }

        public NameOfSyntax(TextSpan span, ExpressionSyntax expression) : base(span)
        {
            Expression = expression;
        }
    }

    public sealed class DefaultSyntax : ExpressionSyntax
    {
        public TypeSyntax Type { get; }

        public DefaultSyntax(TextSpan span, TypeSyntax type) : base(span)
        {
            Type = type;
        }
    }

    /// <summary>expr is T / expr is T name (declaration pattern)</summary>
    public sealed class IsSyntax : ExpressionSyntax
    {
        public ExpressionSyntax Expression { get; }
        public TypeSyntax Type { get; }
        /// <summary>Declared variable name for `is T x`; null otherwise.</summary>
        public string DeclaredName { get; }

        public IsSyntax(TextSpan span, ExpressionSyntax expression, TypeSyntax type, string declaredName)
            : base(span)
        {
            Expression = expression;
            Type = type;
            DeclaredName = declaredName;
        }
    }

    public sealed class AsSyntax : ExpressionSyntax
    {
        public ExpressionSyntax Expression { get; }
        public TypeSyntax Type { get; }

        public AsSyntax(TextSpan span, ExpressionSyntax expression, TypeSyntax type) : base(span)
        {
            Expression = expression;
            Type = type;
        }
    }

    public sealed class InitializerSyntax : SyntaxNode
    {
        public enum InitializerKind
        {
            /// <summary>new T { A = 1, B = 2 }</summary>
            Object,
            /// <summary>new List&lt;int&gt; { 1, 2 } — elements added via Add.</summary>
            Collection,
        }

        public sealed class Entry
        {
            /// <summary>Member name for object initializers; null for collection elements.</summary>
            public string MemberName;
            /// <summary>Single value: an object-initializer RHS, or a one-arg collection element.</summary>
            public ExpressionSyntax Value;
            /// <summary>Multi-value collection element `{ a, b }` → Add(a, b) (e.g. dictionary init); null otherwise.</summary>
            public IReadOnlyList<ExpressionSyntax> Elements;
        }

        public InitializerKind Kind { get; }
        public IReadOnlyList<Entry> Entries { get; }

        public InitializerSyntax(TextSpan span, InitializerKind kind, IReadOnlyList<Entry> entries) : base(span)
        {
            Kind = kind;
            Entries = entries;
        }
    }

    public sealed class ObjectCreationSyntax : ExpressionSyntax
    {
        public TypeSyntax Type { get; }
        public IReadOnlyList<ArgumentSyntax> Arguments { get; }
        public InitializerSyntax Initializer { get; }

        public ObjectCreationSyntax(TextSpan span, TypeSyntax type,
            IReadOnlyList<ArgumentSyntax> arguments, InitializerSyntax initializer)
            : base(span)
        {
            Type = type;
            Arguments = arguments;
            Initializer = initializer;
        }
    }

    public sealed class ArrayCreationSyntax : ExpressionSyntax
    {
        /// <summary>Element type; null for implicitly typed `new[] { ... }`.</summary>
        public TypeSyntax ElementType { get; }
        /// <summary>Length expression `new T[n]`; null when an initializer supplies the elements.</summary>
        public ExpressionSyntax Length { get; }
        public IReadOnlyList<ExpressionSyntax> Initializer { get; }

        public ArrayCreationSyntax(TextSpan span, TypeSyntax elementType, ExpressionSyntax length,
            IReadOnlyList<ExpressionSyntax> initializer)
            : base(span)
        {
            ElementType = elementType;
            Length = length;
            Initializer = initializer;
        }
    }

    /// <summary>Tuple literal (1, "a") — ValueTuple at runtime.</summary>
    public sealed class TupleSyntax : ExpressionSyntax
    {
        public IReadOnlyList<ExpressionSyntax> Elements { get; }

        public TupleSyntax(TextSpan span, IReadOnlyList<ExpressionSyntax> elements) : base(span)
        {
            Elements = elements;
        }
    }

    public sealed class ParenthesizedSyntax : ExpressionSyntax
    {
        public ExpressionSyntax Expression { get; }

        public ParenthesizedSyntax(TextSpan span, ExpressionSyntax expression) : base(span)
        {
            Expression = expression;
        }
    }

    /// <summary>`expr — dump sugar; formats the result verbosely.</summary>
    public sealed class DumpSyntax : ExpressionSyntax
    {
        public ExpressionSyntax Expression { get; }

        public DumpSyntax(TextSpan span, ExpressionSyntax expression) : base(span)
        {
            Expression = expression;
        }
    }

    /// <summary>x =&gt; body / (a, b) =&gt; body. Interpreted; bound to a delegate type at call sites (P1).</summary>
    public sealed class LambdaSyntax : ExpressionSyntax
    {
        public IReadOnlyList<string> Parameters { get; }
        public ExpressionSyntax Body { get; }

        public LambdaSyntax(TextSpan span, IReadOnlyList<string> parameters, ExpressionSyntax body) : base(span)
        {
            Parameters = parameters;
            Body = body;
        }
    }
}
