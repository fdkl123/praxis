using System.Text;
using Ecs.Feval.Text;

namespace Ecs.Feval.Errors
{
    /// <summary>A positioned diagnostic message with a stable error code.</summary>
    public sealed class Diagnostic
    {
        public string Code { get; }
        public string Message { get; }
        public TextSpan Span { get; }

        public Diagnostic(string code, string message, TextSpan span)
        {
            Code = code;
            Message = message;
            Span = span;
        }

        /// <summary>
        /// Renders "(line,col): CODE: message" followed by the offending line
        /// with a caret marker under the span.
        /// </summary>
        public string Render(SourceText source)
        {
            var (line, column) = source.GetPosition(Span.Start);
            var sb = new StringBuilder();
            sb.Append('(').Append(line).Append(',').Append(column).Append("): ")
              .Append(Code).Append(": ").Append(Message);

            var lineText = source.GetLineText(line);
            if (lineText.Length > 0)
            {
                sb.AppendLine();
                sb.AppendLine(lineText);
                var caretCount = Span.Length > 0 ? Span.Length : 1;
                var maxCarets = lineText.Length - (column - 1);
                if (caretCount > maxCarets) caretCount = maxCarets > 0 ? maxCarets : 1;
                sb.Append(new string(' ', column - 1)).Append(new string('^', caretCount));
            }
            return sb.ToString();
        }

        public override string ToString() => $"{Code}: {Message} @{Span}";
    }
}
