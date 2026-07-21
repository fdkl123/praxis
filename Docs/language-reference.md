# Praxis Language Reference

Praxis is an **interpreter** for C# expressions and statements — not a compiler. It evaluates against live objects through reflection, following real C# semantics. Any unsupported construct produces a **positioned error** (with line/column and an error code); nothing fails silently.

One *submission* is a piece of text that may contain multiple `;`-separated statements; the result is the value of the last value-producing statement. Variables, `using` directives, and `ans` (the previous result) persist across submissions within a session.

---

## Capability overview

| Capability | Supported | Notes |
|---|---|---|
| Full expression set | ✅ | All operators, casts, is/as, typeof/nameof/default, `new` + initializers, indexers (get & set), interpolation, tuples |
| Statements & control flow | ✅ | if/else, for, foreach, while, blocks `{}`, break/continue, `;` multi-statement, block scoping |
| Generic types/methods/inference | ✅ | Nested type args `Get<List<int>>()`, structural inference |
| Lambdas / delegates / LINQ (method syntax) | ✅ | Interpreted, bound to the target delegate type; `list.Where(x => x.hp < 10).Select(x => x.name)` |
| Extension methods | ✅ | Resolved by imported-namespace visibility |
| Full reflection | ✅ | GetType/GetField/GetMethod/Invoke |
| async/await | ⚠️ | You can call existing Task APIs (`.Result` / `.GetAwaiter().GetResult()` / `.Status`); **`await` is not interpreted** |
| Tuples | ✅ | `(1, "a")`, `.Item1` (up to 8 elements) |
| Declaring class/interface/namespace | ❌ | Compiler territory — use HybridCLR to hot-load new types, then drive them via Praxis |
| LINQ query syntax `from…select` | ❌ | Use method syntax |
| record / dynamic / unsafe / pointers | ❌ | — |

---

## Literals

- **Integers**: `42`, hex `0x1F`, binary `0b101`, digit separators `1_000`, suffixes `L`/`U`/`UL`. Unsuffixed literals take `int`→`uint`→`long`→`ulong` by magnitude.
- **Reals**: `1.5` is **double** by default; suffixes `f`/`d`/`m`; scientific `1.5e-2`.
- **Char/string**: full escapes `\n \t \" \\ \uXXXX`; verbatim `@"c:\tmp"`; interpolation `$"x={v}"`, `$"{v:F2}"`, `$"{v,10}"` with `{{`/`}}` escapes and nesting.
- `true` / `false` / `null`; all type keywords (`int bool string object …`).

## Operators (full C# precedence)

Arithmetic `+ - * / %`, comparison `== != < > <= >=`, logical `&& || !` (short-circuit), bitwise `& | ^ ~ << >>`, ternary `?:`, `??`, `?.` / `?[]` (null-propagating chains), C-style casts `(long)x`, `is` / `as` / `is T name`, unary `+ - ! ~`, `++ --` (pre/post).

Key semantics (all matching real C#):
- `"a" + null` → `"a"` (null treated as empty, no exception)
- Overload resolution and argument passing follow C# implicit numeric widening: `longField.Equals(26124)` → true
- Member lookup combines Instance | Static, so statics are reachable through instance chains: `obj.StaticMember`
- `1 == 2` → false; `(1 + 2) * 3` → 9

## Assignment & lvalues

`=` and compound `+= -= *= /= %= &= |= ^= <<= >>= ??=`. Valid targets: variables, member chains, and **indexers** (`dict["k"] = v`, `arr[0] = v` truly write).

**Struct write-back**: `transform.position.x = 5` mutates the boxed `Vector3` and writes it back through the `position` setter — so struct-member assignment actually takes effect.

## Statements & control flow

```csharp
var sum = 0;
for (var i = 1; i <= 100; i++) { sum += i; }
sum                                  // 5050

foreach (var e in enemies) { if (e.hp < 10) e.hp = 100; }

var weak = enemies.Where(e => e.hp < 10).ToList();
```

- Blocks `{}` have their own scope; a block-local `var` doesn't leak outward but can write outer variables.
- An **iteration cap** (default 100k per evaluation, configurable) prevents runaway loops from freezing the host main thread → raises `FE0404`.

## Generics / lambdas / LINQ

- Explicit type arguments (nested / arrays): `Foo<List<int>>()`, `Bar<int[]>()`.
- Structural inference: `items.First()` infers T from `IEnumerable<T>`.
- Lambdas are interpreted and bound to the target delegate type (Func/Action/Predicate/Comparison, up to 3 parameters). On IL2CPP, if a value-type generic instantiation is missing AOT code, you get a targeted error (add it to AOTGenericReferences or use a HybridCLR interpreter assembly).

## Built-in commands

Bare references auto-invoke: `vars` (list session variables), `usings` (list imports), `help`. Backquote `` `expr `` performs a verbose dump. `#` and `//` are line comments.

## Error model

Every error carries an error code, `(line, col)`, and a caret marker. Code ranges: FE01xx lexical / FE02xx syntactic / FE03xx binding / FE04xx runtime / FE05xx pipeline. Binding errors include candidate signatures, a did-you-mean suggestion, and an IL2CPP-stripping hint when applicable.

```
(1,12): FE0304: 'System.String' has no member 'lenght' — did you mean Length?
"abc".lenght
           ^^^^^^
```

The `SemanticCorrectnessTests` suite pins these semantics against the pitfalls naive reflection interpreters commonly get wrong.

## Differences from a compiler (Roslyn)

Praxis is checked against Roslyn's `CSharpScript` by a differential test harness
(`Tools/Praxis.DiffTest`) over a broad expression battery. All results match except a small,
documented set where a **dynamic interpreter** intentionally differs from a **compiler** —
none are wrong values, and the harness fails only on divergences outside this set:

- **Runtime-unchecked arithmetic/conversions.** Roslyn rejects *constant* overflow at compile
  time (`2147483647 + 1`, `(byte)300`, `(uint)-1`, `(short)70000`, `uint.MaxValue + 1u`); Praxis
  has no constant-folding phase and simply computes the unchecked runtime result — which is what
  the same code does at runtime in C#, and what you want at a REPL.
- **The untyped `null` literal.** `null ?? 5` is a compile error in C# (the literal has no type);
  Praxis resolves it dynamically to `5`.
- **Type-only differences (values equal).** `1u + 1` is `uint` in C# because the `int` constant
  provably fits `uint`; Praxis, working on runtime types, yields `long` (as the non-constant form
  `1u + i` does in C#). `true ? 1 : 2.0` has static common type `double` in C# (→ `1.0`); Praxis
  returns the taken branch's value `1` (int). The numeric value is identical; only the boxed type
  differs.

