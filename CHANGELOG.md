# Changelog

This project follows semantic versioning.

## [0.1.0] — unreleased

First feature-complete release: an embedded C# runtime for Unity — a self-built, reflection-based interpreter.

### Language core (Praxis.Core, pure C#, zero Unity dependency)
- Full Lexer + three-layer Parser (statement / expression Pratt / type) with generic-vs-less-than and cast-vs-grouping disambiguation.
- Full expression set: all operators (short-circuit / ternary / `??` / `?.` / `?[]`), C-style casts, is/as, typeof/nameof/default, `new` + object/collection initializers, indexer get & set, string interpolation, tuples.
- Statements & control flow: if/else, for, foreach, while, blocks `{}`, break/continue, `;` multi-statement, block scoping, iteration cap against runaway loops.
- Generics (nested explicit args + structural inference), interpreted lambdas (`InterpretedFunc<>` adapters), extension methods, LINQ method syntax, named arguments.
- ConversionEngine (implicit numeric/reference/boxing/nullable/enum/user op) separate from overload resolution; LValue protocol with **struct write-back**.
- Execution Pipeline (Preprocess → Parse(AstCache) → Bind → Optimize → Execute → Format) + AliasStage (aliases / `$*` macros).
- Six-part context model; IReflectionProvider + MemberCache + composite chain (HybridCLR seam).
- Built-in commands vars/usings/help; completion provider (member + prefix); ValueTuple; Task interop (await not interpreted).
- 306 NUnit tests including `SemanticCorrectnessTests` (real-C#-semantics regression suite), `UnsupportedConstructTests` (pins the "unsupported constructs fail loudly with a targeted diagnostic" contract), and challenge-response auth coverage, plus a Roslyn differential harness (`Tools/Praxis.DiffTest`, 343 cases across expressions, statements, control flow, and BCL; 0 unexpected divergences).
- Differential-harness-driven correctness fixes:
  - Nullable `GetValueOrDefault` (value & null receivers) and lifted nullable operators (`(int?)null + 5` → null; relational → false).
  - Lambda return-type inference for indexed `Select((x,i)=>…)`, `SelectMany`, and two-source `Zip`.
  - Overload resolution: C# "better function member" tie-break (`int→long` beats `int→double`); selector aggregates (`Sum`/`Max`/`Min`) bind to the type the selector actually returns; **params-array expansion** (`string.Format`/`Concat`/`Join` with N args).
  - Dictionary/multi-arg collection initializers `{ { k, v } }`; string-literal interning (`ReferenceEquals("a","a")` is true).
  - Interpolation formats with `InvariantCulture` for reproducible output across device locales (documented divergence from C#'s CurrentCulture).

### Transport (Praxis.Transport, pure .NET, shared with the CLI by source)
- Wire protocol v2: 4-byte length framing + UTF-8 JSON.
- TCP eval service + PraxisClient; UDP broadcast/multicast discovery + `--scan CIDR` fallback.
- Challenge-response authentication (HMAC-SHA256 over a per-connection nonce — the token never travels the wire; nonce-bound against replay; constant-time compare; 3-strike lockout); remote `complete` op; watch/observe streaming sample events.

### Unity integration (Praxis.UnityBridge)
- `PraxisService` facade; main-thread EvalScheduler (dual frame budget, unified marshalling for eval/complete/watch).
- **Loopback bind by default** (`AllowLanAccess` opt-in for LAN, which pairs with a token); discovery only announced when LAN-exposed.
- Development-only security gate; `PRAXIS_DISABLE` full strip; Unity object formatter; HybridCLR AssemblyLoad hook.

### Surfaces
- **In-game console**: code-built uGUI terminal (built-in font, zero asset dependency), always-visible toggle button + three-finger gesture + backquote; `:clear :log :alias :help`.
- **Editor window** `Window/Praxis Console`: local + remote modes, host discovery, history persistence.
- **CLI** `praxis`: eval/repl/discover, pure stdio + `--json`.
- **MCP server** `praxis mcp`: praxis_eval / discover / context_info / workspace_snapshot / observe.

### On-device verification
- Android 12, IL2CPP ARM64: all four surfaces verified — CLI remote eval (struct write-back / LINQ / control flow), in-game console keyboard input, MCP, collaborative debugging (remote reads the phone console + shared session).
- IL2CPP deployment pitfalls resolved (see `Docs/integration-guide.md`).

### Documentation
- `Docs/`: language reference, architecture, protocol, CLI/MCP, integration guide.
