using System;
using System.Collections.Generic;
using System.Text;

namespace Ecs.Feval.Ui
{
    public enum ConsoleLineKind
    {
        Input,
        Result,
        Error,
        Info,
        Log,
        LogWarning,
        LogError,
    }

    /// <summary>Ring buffer of console lines rendered to one rich-text block.</summary>
    public sealed class OutputBuffer
    {
        private struct Line
        {
            public string Text;
            public ConsoleLineKind Kind;
        }

        private readonly Line[] _lines;
        private int _start;
        private int _count;
        private string _rendered;
        private bool _dirty = true;

        public int Capacity { get; }
        /// <summary>Hard cap on a single line to keep TMP happy with huge dumps.</summary>
        public int MaxLineChars { get; set; } = 4096;

        public event Action Changed;

        public OutputBuffer(int capacity = 512)
        {
            Capacity = capacity;
            _lines = new Line[capacity];
        }

        public void Append(string text, ConsoleLineKind kind)
        {
            if (text == null) text = "";
            if (text.Length > MaxLineChars)
                text = text.Substring(0, MaxLineChars) + " …[truncated]";

            var index = (_start + _count) % Capacity;
            if (_count == Capacity)
                _start = (_start + 1) % Capacity;
            else
                _count++;
            _lines[index] = new Line { Text = text, Kind = kind };
            _dirty = true;
            Changed?.Invoke();
        }

        public void Clear()
        {
            _start = 0;
            _count = 0;
            _dirty = true;
            Changed?.Invoke();
        }

        public string RenderRichText()
        {
            if (!_dirty)
                return _rendered;

            var sb = new StringBuilder();
            for (var i = 0; i < _count; i++)
            {
                var line = _lines[(_start + i) % Capacity];
                var color = ColorOf(line.Kind);
                sb.Append("<color=").Append(color).Append('>')
                  .Append(Escape(line.Text))
                  .Append("</color>\n");
            }
            _rendered = sb.ToString();
            _dirty = false;
            return _rendered;
        }

        private static string ColorOf(ConsoleLineKind kind) => kind switch
        {
            ConsoleLineKind.Input => "#8BE28B",
            ConsoleLineKind.Error => "#F27070",
            ConsoleLineKind.Info => "#9A9A9A",
            ConsoleLineKind.Log => "#C8C8C8",
            ConsoleLineKind.LogWarning => "#E8D26B",
            ConsoleLineKind.LogError => "#F29A70",
            _ => "#FFFFFF",
        };

        private static string Escape(string text) =>
            text.Replace("<", "<​"); // break rich-text tags without altering visible text
    }
}
