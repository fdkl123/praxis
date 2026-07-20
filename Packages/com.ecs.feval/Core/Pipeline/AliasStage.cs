using System.Text;

namespace Ecs.Feval.Pipeline
{
    /// <summary>
    /// Preprocess stage that expands session aliases/macros before parsing. The first
    /// whitespace-delimited token of the input is matched against SessionContext.Aliases:
    ///   - alias "hp" = "player.health"       →  "hp"        becomes "player.health"
    ///   - macro "give" = "Inventory.Add($*)"  →  "give sword" becomes "Inventory.Add(sword)"
    /// A macro (expansion containing "$*") splices the remaining input text at $*; a plain
    /// alias with trailing text leaves the remainder appended (so "hp.ToString()" works when
    /// hp aliases player.health → "player.health.ToString()"). Expansion is single-pass to
    /// avoid recursion loops.
    /// </summary>
    public sealed class AliasStage : IPipelineStage
    {
        public const string MacroArgMarker = "$*";

        public string Name => "alias";

        public void Run(PipelineData data)
        {
            var input = data.Input;
            if (string.IsNullOrEmpty(input) || data.Session.Aliases.Count == 0)
                return;

            // leading token = up to first whitespace or the first non-identifier char
            var i = 0;
            while (i < input.Length && char.IsWhiteSpace(input[i])) i++;
            var start = i;
            while (i < input.Length && (char.IsLetterOrDigit(input[i]) || input[i] == '_')) i++;
            if (i == start)
                return; // input doesn't begin with a name

            var head = input.Substring(start, i - start);
            if (!data.Session.Aliases.TryGetValue(head, out var expansion))
                return;

            var rest = input.Substring(i); // includes leading whitespace, e.g. " sword" or ".ToString()"

            string expanded;
            var markerIndex = expansion.IndexOf(MacroArgMarker, System.StringComparison.Ordinal);
            if (markerIndex >= 0)
            {
                var sb = new StringBuilder(expansion.Length + rest.Length);
                sb.Append(expansion, 0, markerIndex)
                  .Append(rest.Trim())
                  .Append(expansion, markerIndex + MacroArgMarker.Length,
                          expansion.Length - markerIndex - MacroArgMarker.Length);
                expanded = sb.ToString();
            }
            else
            {
                expanded = expansion + rest;
            }

            data.Input = input.Substring(0, start) + expanded;
        }
    }
}
