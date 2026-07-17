using System;
using System.Collections.Generic;

namespace Ecs.Feval.Text
{
    /// <summary>
    /// Immutable wrapper over an input string with precomputed line starts,
    /// mapping absolute offsets to 1-based (line, column) positions.
    /// </summary>
    public sealed class SourceText
    {
        private readonly int[] _lineStarts;

        public string Text { get; }
        public int Length => Text.Length;
        public char this[int index] => Text[index];

        public SourceText(string text)
        {
            Text = text ?? string.Empty;
            _lineStarts = ComputeLineStarts(Text);
        }

        private static int[] ComputeLineStarts(string text)
        {
            var starts = new List<int> { 0 };
            for (var i = 0; i < text.Length; i++)
            {
                if (text[i] == '\n')
                    starts.Add(i + 1);
                else if (text[i] == '\r' && (i + 1 >= text.Length || text[i + 1] != '\n'))
                    starts.Add(i + 1);
            }
            return starts.ToArray();
        }

        /// <summary>1-based line and column for an absolute character offset.</summary>
        public (int Line, int Column) GetPosition(int offset)
        {
            if (offset < 0) offset = 0;
            if (offset > Text.Length) offset = Text.Length;

            var lo = 0;
            var hi = _lineStarts.Length - 1;
            while (lo < hi)
            {
                var mid = lo + (hi - lo + 1) / 2;
                if (_lineStarts[mid] <= offset) lo = mid;
                else hi = mid - 1;
            }
            return (lo + 1, offset - _lineStarts[lo] + 1);
        }

        public string GetLineText(int line)
        {
            var index = line - 1;
            if (index < 0 || index >= _lineStarts.Length) return string.Empty;
            var start = _lineStarts[index];
            var end = index + 1 < _lineStarts.Length ? _lineStarts[index + 1] : Text.Length;
            return Text.Substring(start, end - start).TrimEnd('\r', '\n');
        }

        public string Substring(TextSpan span)
        {
            if (span.Start >= Text.Length) return string.Empty;
            var length = Math.Min(span.Length, Text.Length - span.Start);
            return Text.Substring(span.Start, length);
        }

        public override string ToString() => Text;
    }
}
