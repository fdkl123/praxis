using System;

namespace Ecs.Feval.Text
{
    /// <summary>Half-open character range [Start, End) within a source text.</summary>
    public readonly struct TextSpan : IEquatable<TextSpan>
    {
        public int Start { get; }
        public int Length { get; }
        public int End => Start + Length;

        public TextSpan(int start, int length)
        {
            if (start < 0) throw new ArgumentOutOfRangeException(nameof(start));
            if (length < 0) throw new ArgumentOutOfRangeException(nameof(length));
            Start = start;
            Length = length;
        }

        public static TextSpan FromBounds(int start, int end) => new TextSpan(start, end - start);

        public static TextSpan Between(TextSpan first, TextSpan last) =>
            FromBounds(first.Start, last.End);

        public bool Contains(int position) => position >= Start && position < End;

        public bool Equals(TextSpan other) => Start == other.Start && Length == other.Length;
        public override bool Equals(object obj) => obj is TextSpan other && Equals(other);
        public override int GetHashCode() => (Start * 397) ^ Length;
        public override string ToString() => $"[{Start}..{End})";
    }
}
