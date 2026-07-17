using System.Collections.Generic;
using Ecs.Feval.Text;

namespace Ecs.Feval.Syntax
{
    /// <summary>A lexical token. <see cref="Value"/> carries the parsed literal value if any.</summary>
    public readonly struct Token
    {
        public TokenKind Kind { get; }
        public TextSpan Span { get; }
        /// <summary>Raw source text of the token.</summary>
        public string Text { get; }
        /// <summary>Parsed literal value (numeric/string/char), predefined type, or structured data.</summary>
        public object Value { get; }

        public Token(TokenKind kind, TextSpan span, string text, object value = null)
        {
            Kind = kind;
            Span = span;
            Text = text;
            Value = value;
        }

        public bool Is(TokenKind kind) => Kind == kind;

        public override string ToString() => $"{Kind} '{Text}' {Span}";
    }

    /// <summary>Structured payload of an interpolated string token ($"..." / $@"...").</summary>
    public sealed class InterpolatedStringData
    {
        public sealed class Part
        {
            /// <summary>Literal text fragment (escapes already resolved); null for interpolation parts.</summary>
            public string Text;
            /// <summary>Span of the embedded expression source; valid when <see cref="Text"/> is null.</summary>
            public TextSpan ExpressionSpan;
            /// <summary>Optional alignment expression span (after ','), zero-length if absent.</summary>
            public TextSpan AlignmentSpan;
            public bool HasAlignment;
            /// <summary>Optional format string (after ':'), null if absent.</summary>
            public string Format;
        }

        public List<Part> Parts { get; } = new List<Part>();
    }
}
