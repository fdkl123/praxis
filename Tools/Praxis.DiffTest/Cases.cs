namespace Praxis.DiffTest;

/// <summary>
/// Adversarial battery — expressions, statements, control flow, and BCL usage at the edges
/// where a reflection interpreter tends to diverge from C#. Each case is evaluated by both
/// Praxis and Roslyn; submissions may declare locals (a fresh runtime per case keeps the two
/// oracles isolated). REPL semantics: the value of the last expression is the result.
/// </summary>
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

        // ================= statements & control flow (REPL: last expression is the result) =========

        // ---- local variables, assignment, compound assignment
        "var x = 5; x + 1", "int x = 5; x += 3; x", "var x = 5; x *= 2; x",
        "var x = 20; x -= 8; x", "var x = 17; x /= 5; x", "var x = 17; x %= 5; x",
        "var x = 3; x <<= 2; x", "var x = 40; x >>= 2; x", "var x = 6; x &= 3; x",
        "var x = 6; x |= 1; x", "var x = 6; x ^= 2; x",
        "var a = 1; var b = 2; a + b", "var s = \"a\"; s += \"b\"; s += \"c\"; s",

        // ---- pre/post increment semantics
        "var i = 5; i++", "var i = 5; ++i", "var i = 5; i++; i", "var i = 5; i--; i",
        "var i = 5; var j = i++; j", "var i = 5; var j = ++i; j",

        // ---- if / else
        "var x = 10; if (x > 5) x = 1; else x = 2; x",
        "var x = 3; if (x > 5) x = 1; else x = 2; x",
        "var x = 7; if (x > 10) x = 1; else if (x > 5) x = 2; else x = 3; x",

        // ---- for
        "var s = 0; for (var i = 0; i < 5; i++) s += i; s",
        "var s = 0; for (var i = 1; i <= 100; i++) s += i; s",
        "var p = 1; for (var i = 1; i <= 5; i++) p *= i; p",
        "var c = 0; for (var i = 0; i < 3; i++) for (var j = 0; j < 3; j++) c++; c",

        // ---- foreach
        "var s = 0; foreach (var i in new[] { 1, 2, 3, 4 }) s += i; s",
        "var s = \"\"; foreach (var w in new[] { \"a\", \"b\", \"c\" }) s += w; s",
        "var s = 0; foreach (var i in Enumerable.Range(1, 10)) s += i; s",

        // ---- while
        "var i = 0; while (i < 10) i++; i",
        "var n = 1; var c = 0; while (n < 100) { n *= 2; c++; } c",

        // ---- break / continue
        "var n = 0; for (var i = 0; i < 10; i++) { if (i == 5) break; n++; } n",
        "var n = 0; for (var i = 0; i < 10; i++) { if (i % 2 == 0) continue; n++; } n",
        "var s = 0; foreach (var i in new[] { 1, 2, 3, 4, 5 }) { if (i > 3) break; s += i; } s",

        // ---- block scope
        "var x = 5; { var y = 10; x += y; } x",
        "var x = 1; if (true) { var y = 2; x = x + y; } x",

        // ---- ternary chains as statements
        "var x = 3; var y = x > 0 ? \"pos\" : \"neg\"; y",
        "var x = 0; var y = x > 0 ? 1 : x < 0 ? -1 : 0; y",

        // ================= collections mutated over statements =================
        "var a = new int[3]; a[0] = 5; a[1] = 10; a[0] + a[1]",
        "var a = new[] { 1, 2, 3 }; a[1] += 10; a[1]",
        "var a = new[] { 1, 2, 3 }; a[0]++; a[0]",
        "var list = new List<int>(); list.Add(1); list.Add(2); list.Add(3); list.Count",
        "var list = new List<int> { 1, 2, 3 }; list.RemoveAt(0); list[0]",
        "var d = new Dictionary<string, int>(); d[\"a\"] = 1; d[\"b\"] = 2; d[\"a\"] + d[\"b\"]",
        "var d = new Dictionary<string, int> { { \"x\", 10 } }; d.ContainsKey(\"x\")",
        "var set = new HashSet<int> { 1, 2, 2, 3 }; set.Count",
        "var q = new Queue<int>(); q.Enqueue(1); q.Enqueue(2); q.Dequeue()",
        "var st = new Stack<int>(); st.Push(1); st.Push(2); st.Pop()",

        // ================= deeper BCL =================

        // ---- DateTime / TimeSpan (deterministic — fixed constructor values only)
        "new System.DateTime(2020, 1, 1).AddDays(31).Month",
        "new System.DateTime(2020, 2, 1).DayOfWeek.ToString()",
        "(new System.DateTime(2020, 1, 10) - new System.DateTime(2020, 1, 1)).Days",
        "new System.DateTime(2021, 6, 15).Year", "System.TimeSpan.FromHours(2).TotalMinutes",
        "System.TimeSpan.FromMinutes(90).TotalHours", "System.DateTime.IsLeapYear(2020)",

        // ---- StringBuilder / Convert / Format
        "var sb = new System.Text.StringBuilder(); sb.Append(\"a\"); sb.Append(\"b\"); sb.ToString()",
        "var sb = new System.Text.StringBuilder(); sb.Append('x', 3); sb.ToString()",
        "System.Convert.ToInt32(\"123\")", "System.Convert.ToInt32(\"FF\", 16)",
        "System.String.Format(\"{0}-{1}\", 1, 2)", "System.String.Format(\"{0:D3}\", 7)",

        // ---- more string ops
        "\"Hello World\".Replace(\"o\", \"0\")", "\"abcdef\".Substring(2)",
        "\"hello\".StartsWith(\"he\")", "\"hello\".EndsWith(\"lo\")",
        "\"a-b-c\".Split('-').Length", "\"a,b,,c\".Split(',').Length",
        "\"Hello\".ToCharArray().Length", "\"HELLO\".ToLowerInvariant()",
        "\"hello\".IndexOf(\"l\")", "\"hello\".LastIndexOf(\"l\")",
        "string.Concat(\"a\", \"b\", \"c\")", "\"  trim  \".TrimStart().TrimEnd()",
        "\"abc\".Insert(1, \"X\")", "\"abcdef\".Remove(2)",

        // ---- more Math
        "System.Math.Truncate(3.7)", "System.Math.Ceiling(3.1)", "System.Math.Log10(1000.0)",
        "System.Math.Max(1.5, 2.5)", "System.Math.Abs(-5.5)", "System.Math.Abs(-5L)",
        "System.Math.Sign(-3.5)", "System.Math.Round(3.14159, 2)",

        // ---- nullable helpers
        "((int?)null).GetValueOrDefault()", "((int?)5).GetValueOrDefault(9)",
        "((int?)null).GetValueOrDefault(9)", "default(int)", "default(bool)",
        "default(string) == null",

        // ---- more LINQ (projection, grouping, dictionary materialization)
        "new[] { 3, 1, 2 }.OrderByDescending(x => x).First()",
        "new[] { 1, 2, 3, 4, 5 }.Skip(2).Take(2).Sum()",
        "new[] { 1, 2, 3 }.Select((x, i) => x + i).Sum()",
        "new[] { 1, 2, 3, 4 }.GroupBy(x => x % 2).Count()",
        "new[] { 1, 2, 3 }.Aggregate(0, (a, b) => a + b)",
        "string.Join(\",\", new[] { 1, 2, 3 })",
        "new[] { 1, 2, 3 }.ToDictionary(x => x, x => x * x)[3]",
        "Enumerable.Range(1, 10).Where(x => x % 2 == 0).Sum()",
        "new[] { \"ab\", \"cd\" }.SelectMany(s => s).Count()",
        "new[] { 1, 2, 3, 4 }.Last()", "new[] { 1, 2, 3, 4 }.ElementAt(2)",
        "new[] { 1, 2, 3 }.FirstOrDefault(x => x > 5)",
        "new[] { 1, 2, 3, 4 }.TakeWhile(x => x < 3).Count()",
        "new[] { 1, 2, 3, 4 }.SkipWhile(x => x < 3).Count()",
        "new[] { 3, 1, 2 }.OrderBy(x => x).ToArray()[0]",
        "Enumerable.Range(1, 5).Reverse().First()",
        "new[] { 1, 1, 2, 3, 3, 3 }.GroupBy(x => x).Select(g => g.Count()).Max()",

        // ================= next batch: params, formatting, enums, nullable, null-conditional ====

        // ---- params-array expansion
        "string.Concat(\"a\", \"b\", \"c\", \"d\")",
        "string.Format(\"{0}{1}{2}{3}\", 1, 2, 3, 4)",
        "System.Math.Max(System.Math.Max(1, 2), 3)",
        "string.Join(\", \", 1, 2, 3, 4)",
        "new[] { 1, 2, 3 }.Concat(new[] { 4, 5 }).Count()",

        // ---- string formatting / alignment in interpolation
        "$\"{42:X}\"", "$\"{42:X4}\"", "$\"{255:x}\"", "$\"{3.14159:F2}\"",
        "$\"{42,5}\"", "$\"{42,-5}|\"", "$\"{1234567:N0}\"", "$\"{0.5:P0}\"",
        "42.ToString(\"X\")", "255.ToString(\"D5\")", "(3.14159).ToString(\"F3\")",

        // ---- enums: flags, HasFlag, Parse, comparison
        "System.DayOfWeek.Monday < System.DayOfWeek.Friday",
        "(System.AttributeTargets.Class | System.AttributeTargets.Method).HasFlag(System.AttributeTargets.Class)",
        "(int)(System.AttributeTargets.Class | System.AttributeTargets.Method)",
        "System.Enum.Parse(typeof(System.DayOfWeek), \"Tuesday\").ToString()",
        "System.DayOfWeek.Wednesday.ToString()", "(System.DayOfWeek)3",

        // ---- nullable arithmetic & lifted operators
        "(int?)5 + (int?)3", "(int?)null + 5", "(int?)5 * 2", "(int?)5 > 3",
        "(int?)null == null", "(int?)5 == 5", "(int?)5 ?? 0",
        "(int?)null ?? (int?)7", "(double?)1.5 + 2.5",

        // ---- null-conditional chains
        "((string)null)?.Length ?? -1", "\"abc\"?.Length",
        "((int[])null)?.Length ?? -1", "new[] { 1, 2 }?.Length",
        "((string)null)?.ToUpper()?.Length ?? -9",

        // ---- nested generics
        "new Dictionary<string, List<int>> { { \"a\", new List<int> { 1, 2 } } }[\"a\"].Count",
        "new List<List<int>> { new List<int> { 1 }, new List<int> { 2, 3 } }.Sum(l => l.Count)",
        "new Dictionary<int, string> { { 1, \"one\" }, { 2, \"two\" } }[2]",

        // ---- deeper LINQ (selectors on aggregates, ordering, lookups, Zip)
        "new[] { 1, 2, 3, 4 }.Sum(x => x * x)", "new[] { 1, 2, 3 }.Max(x => x * 2)",
        "new[] { 1.0, 2.0, 3.0 }.Average()",
        "new[] { \"bb\", \"a\", \"ccc\" }.OrderBy(s => s.Length).ThenBy(s => s).First()",
        "new[] { 3, 1, 2, 1 }.OrderBy(x => x).ThenByDescending(x => x).Last()",
        "new[] { 1, 2, 3 }.Zip(new[] { 10, 20, 30 }, (a, b) => a + b).Sum()",
        "new[] { 1, 2, 3 }.Count(x => x > 1)",
        "Enumerable.Range(1, 5).Aggregate(1, (a, b) => a * b)",
        "new[] { 1, 2, 3, 4 }.ToLookup(x => x % 2)[0].Count()",
        "new[] { 1, 2, 3 }.DefaultIfEmpty(99).First()",
        "new int[0].DefaultIfEmpty(99).First()",
        "new[] { 5, 3, 9, 1 }.OrderByDescending(x => x).Take(2).Sum()",

        // ---- comparisons / identity on references
        "\"abc\" == \"abc\"", "object.ReferenceEquals(\"a\", \"a\")",
        "object.Equals(1, 1)", "\"abc\".CompareTo(\"abd\") < 0",
        "string.Compare(\"a\", \"b\") < 0", "\"A\".Equals(\"a\", System.StringComparison.OrdinalIgnoreCase)",

        // ---- array utilities
        "System.Array.IndexOf(new[] { 10, 20, 30 }, 20)",
        "new[] { 3, 1, 2 }.Length", "System.Array.Empty<int>().Length",
    };
}
