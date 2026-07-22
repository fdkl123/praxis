using System.Collections;
using System.Globalization;
using System.Text;
using Microsoft.CodeAnalysis.CSharp.Scripting;
using Microsoft.CodeAnalysis.Scripting;
using Praxis;

namespace Praxis.DiffTest;

/// <summary>
/// Differential correctness harness: evaluate the same C# expression through Praxis and
/// through Roslyn's CSharpScript, then compare value+type+exception. Any divergence is a
/// candidate Praxis bug. Exit code = number of divergences.
/// </summary>
public static class Program
{
    private static readonly string[] Imports = { "System", "System.Linq", "System.Collections.Generic" };

    /// <summary>
    /// Expressions where Praxis intentionally diverges from Roslyn because Praxis is a
    /// dynamic interpreter (runtime-unchecked, no compile-time constant folding / static
    /// conditional typing). These are documented in Docs/language-reference.md and are NOT
    /// bugs — the harness fails only on divergences OUTSIDE this set.
    /// </summary>
    private static readonly HashSet<string> KnownDivergences = new()
    {
        // Roslyn rejects at compile time (constant overflow/conversion); a REPL should
        // just compute the runtime-unchecked result.
        "2147483647 + 1", "uint.MaxValue + 1u", "0 - 1u", "(byte)300", "(uint)-1", "(short)70000",
        // Roslyn rejects the untyped null literal; Praxis resolves it dynamically.
        "null ?? 5",
        // Type-only differences (values are numerically equal): the int-constant-fits-in-uint
        // promotion rule, and static-vs-dynamic typing of a conditional's common type.
        "1u + 1", "true ? 1 : 2.0",
        // Praxis formats interpolation with InvariantCulture for reproducible output across device
        // locales (a debug tool shouldn't render differently on a zh-CN vs en-US phone); C#'s $"…"
        // uses CurrentCulture, so culture-sensitive specifiers like P/N can differ ("50 %" vs "50%").
        "$\"{0.5:P0}\"",
    };

    public static async Task<int> Main()
    {
        Console.OutputEncoding = Encoding.UTF8;

        var roslyn = ScriptOptions.Default
            .WithImports(Imports)
            .WithReferences(typeof(object).Assembly, typeof(Enumerable).Assembly, typeof(Uri).Assembly);

        int pass = 0, bothErr = 0, known = 0, unexpected = 0;
        var report = new StringBuilder();

        foreach (var expr in Cases.All)
        {
            // Fresh runtime per case: submissions may declare variables, and a shared session
            // would leak them across cases (and diverge from Roslyn, which evaluates each case
            // independently). Isolation keeps the two oracles comparable.
            var praxis = new PraxisRuntime(initialUsings: Imports);
            var (pOk, pVal, pErr) = EvalPraxis(praxis, expr);
            var (rOk, rVal, rErr) = await EvalRoslyn(roslyn, expr);

            string kind = null, detail = null;
            if (!pOk && !rOk) { bothErr++; continue; }          // both reject — acceptable
            else if (pOk && !rOk) { kind = "PRAXIS-ACCEPTS, ROSLYN-REJECTS"; detail = $"praxis => {pVal}\n    roslyn  => {rErr}"; }
            else if (!pOk && rOk) { kind = "PRAXIS-REJECTS, ROSLYN-ACCEPTS"; detail = $"praxis => {pErr}\n    roslyn  => {rVal}"; }
            else if (pVal != rVal) { kind = "VALUE-DIFF"; detail = $"praxis => {pVal}\n    roslyn => {rVal}"; }
            else { pass++; continue; }

            if (KnownDivergences.Contains(expr))
            {
                known++;
                report.AppendLine($"[known: {kind}] {expr}\n    {detail}");
            }
            else
            {
                unexpected++;
                report.AppendLine($"[!! UNEXPECTED: {kind}] {expr}\n    {detail}");
            }
        }

        Console.WriteLine(report.ToString());
        Console.WriteLine("──────────────────────────────────────────────");
        Console.WriteLine($"cases={Cases.All.Length}  pass={pass}  known-divergences={known}  " +
                          $"both-reject={bothErr}  UNEXPECTED={unexpected}");
        return unexpected; // exit code = only the divergences that are NOT documented
    }

    private static (bool ok, string val, string err) EvalPraxis(PraxisRuntime rt, string expr)
    {
        try
        {
            var r = rt.Evaluate(expr);
            return (true, Norm(r.HasValue ? r.Value : VoidMarker), null);
        }
        catch (Exception ex)
        {
            return (false, null, ex.GetType().Name + ": " + ex.Message);
        }
    }

    private static async Task<(bool ok, string val, string err)> EvalRoslyn(ScriptOptions opts, string expr)
    {
        try
        {
            var v = await CSharpScript.EvaluateAsync<object>(expr, opts);
            return (true, Norm(v), null);
        }
        catch (Exception ex)
        {
            return (false, null, ex.GetType().Name + ": " + ex.Message);
        }
    }

    private static readonly object VoidMarker = new();

    /// <summary>Canonical value+type string so both typing and value differences surface.</summary>
    private static string Norm(object v)
    {
        if (ReferenceEquals(v, VoidMarker)) return "<void>";
        if (v == null) return "null";
        var inv = CultureInfo.InvariantCulture;
        switch (v)
        {
            case string s: return "string:" + s;
            case double d: return "double:" + d.ToString("R", inv);
            case float f: return "float:" + f.ToString("R", inv);
            case decimal m: return "decimal:" + m.ToString(inv);
            case bool b: return "bool:" + (b ? "true" : "false");
            case char c: return "char:" + c;
            case IEnumerable e when v is not string:
                var parts = new List<string>();
                foreach (var item in e) parts.Add(Norm(item));
                return "[" + string.Join(",", parts) + "]";
        }
        var t = v.GetType();
        if (t.IsEnum) return "enum:" + t.Name + "." + v;
        return t.Name + ":" + Convert.ToString(v, inv);
    }
}
