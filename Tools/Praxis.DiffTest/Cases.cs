namespace Praxis.DiffTest;

/// <summary>Adversarial expression battery — edges where a reflection interpreter tends to diverge from C#.</summary>
public static class Cases
{
    public static readonly string[] All =
    {
        // ---- integer arithmetic & promotion
        "1 + 2 * 3", "(1 + 2) * 3", "7 / 2", "7 % 3", "-7 / 2", "-7 % 3",
        "10 / 3", "10 % 3", "2147483647 + 1", "int.MaxValue", "long.MaxValue",
        "byte.MaxValue + 1", "(byte)200 + (byte)100", "(short)3 * (short)4",
        "1u + 1", "1u + 1L", "1L * 2", "3000000000", "5000000000",
        "uint.MaxValue + 1u", "1 - 2", "0 - 1u",

        // ---- floating point & decimal
        "1.5 + 2", "1 + 1.5", "0.1 + 0.2", "1.0 / 3.0", "10.0 / 4",
        "1.5f + 2.5f", "1.5f + 1.5", "1.5m + 2.5m", "10m / 3m", "1f / 3f",
        "2.0 * 3", "5 / 2.0", "3.14159", "1e10", "1.5e-3",

        // ---- char
        "'A' + 1", "(char)('A' + 1)", "(int)'A'", "(char)66", "'a' < 'b'", "'A' + 'B'",

        // ---- comparisons across types
        "1 == 1.0", "1 == 1L", "1L == 1", "'A' == 65", "1.5 > 1", "2 <= 2",
        "1 != 2", "3 >= 3", "1 < 2", "5 > 10",

        // ---- logical & bitwise
        "true && false", "false || true", "!true", "true ^ false",
        "6 & 12", "6 | 12", "6 ^ 12", "~6", "~0", "3 << 3", "17 >> 3",
        "-1 >> 1", "1 << 31", "1u << 31", "255 & 0x0F", "5 & 3 | 2",
        "true & false", "true | false",

        // ---- precedence
        "2 + 3 << 1", "1 << 2 + 3", "true || false && false", "1 + 2 == 3",
        "1 < 2 == true", "5 - 3 - 1", "2 * 3 + 4 * 5",

        // ---- ternary / coalesce / nullable
        "true ? 1 : 2", "false ? 1 : 2", "1 < 2 ? 10 : 20",
        "true ? 1 : 2.0", "null ?? 5", "((string)null) ?? \"x\"",
        "(int?)null ?? 0", "((int?)5).Value", "((int?)5).HasValue",
        "((int?)null).HasValue", "(int?)5 + 1",

        // ---- casts (unchecked)
        "(long)1", "(int)3.9", "(int)-3.9", "(byte)300", "(double)5",
        "(decimal)1.5", "(int)3.99999", "(float)1", "(uint)-1", "(short)70000",
        "(int)3.5", "(int)2.5", "(long)3.7",

        // ---- string
        "\"a\" + \"b\"", "\"a\" + null", "null + \"b\"", "\"a\" + 1 + 2", "1 + 2 + \"a\"",
        "\"Hello\".Substring(1, 3)", "\"Hello\".Length", "\"a,b,c\".Split(',').Length",
        "\"  x  \".Trim()", "\"abc\".ToUpper()", "\"ABC\".ToLower()",
        "\"abc\"[1]", "\"abc\".IndexOf('b')", "\"abc\".Contains(\"b\")",
        "string.Join(\"-\", new[] { \"a\", \"b\", \"c\" })", "\"a\" + true", "\"n=\" + 42",
        "\"x\".PadLeft(3)", "string.IsNullOrEmpty(\"\")",

        // ---- is / as / typeof
        "\"s\" is string", "1 is int", "1 is long", "(object)1 is string",
        "\"s\" as string", "((object)1) as string == null",
        "typeof(int).Name", "typeof(string).FullName", "1.GetType().Name",
        "\"x\".GetType().Name", "(1.5).GetType().Name",

        // ---- Math / BCL
        "System.Math.Max(3, 2)", "System.Math.Min(3, 2)", "System.Math.Abs(-5)",
        "System.Math.Sqrt(16)", "System.Math.Pow(2, 10)", "System.Math.Floor(3.7)",
        "System.Math.Round(2.5)", "System.Math.Round(3.5)", "System.Math.Sign(-3)",
        "int.Parse(\"42\")", "int.MaxValue.ToString()", "42.ToString()",

        // ---- generics / LINQ
        "new[] { 3, 1, 2 }.OrderBy(x => x).First()",
        "System.Linq.Enumerable.Range(1, 5).Sum()",
        "new[] { 1, 2, 3 }.Where(x => x > 1).Count()",
        "new[] { 1, 2, 3 }.Select(x => x * 2).Sum()",
        "new[] { 1, 2, 3, 4 }.Where(x => x % 2 == 0).ToList()",
        "new[] { \"bb\", \"a\", \"ccc\" }.OrderBy(s => s.Length).First()",
        "new List<int> { 1, 2, 3 }.Count", "new[] { 5, 3, 8, 1 }.Max()",
        "new[] { 5, 3, 8, 1 }.Min()", "new[] { 1, 2, 3 }.Average()",
        "new[] { 1, 2, 3 }.Aggregate((a, b) => a + b)",
        "Enumerable.Repeat(7, 3).Count()", "new[] { 1, 2, 3 }.Reverse().First()",
        "new[] { 1, 2, 2, 3 }.Distinct().Count()", "new[] { 1, 2, 3 }.Any(x => x > 2)",
        "new[] { 1, 2, 3 }.All(x => x > 0)", "new[] { 1, 2, 3 }.Contains(2)",

        // ---- tuples
        "(1, 2).Item1", "(1, \"a\").Item2", "(1, 2, 3).Item3",

        // ---- enum
        "(int)System.DayOfWeek.Tuesday", "System.DayOfWeek.Monday.ToString()",
        "(int)System.StringComparison.OrdinalIgnoreCase",

        // ---- interpolation
        "$\"{1 + 1}\"", "$\"{System.Math.PI:F2}\"", "$\"x={42}\"", "$\"{true}\"",
        "$\"{1},{2}\"", "$\"{\"a\".Length}\"",

        // ---- unary / increment-in-expression avoided (statement-y); use unary only
        "-(-5)", "!(1 > 2)", "-5 + 3", "+7",
    };
}
