# Praxis Architecture

Praxis is an embedded C# execution environment for Unity. The core design principle: **the Core knows nothing about Unity** — only the RuntimeBridge does — so the Core can be reused in Godot, a server, or any .NET host.

```
                       Praxis (AI Execution Engine for Unity)
              ┌───────────┴───────────┐
        Language Core          Execution Pipeline
   Lexer/Parsers/Binder/      Preprocess → Parse →
   Invocation/Interpreter     Bind → Optimize → Execute → Format
              └───────────┬───────────┘   (+ cache / alias / plugin slots)
                  Runtime Abstraction
          IReflectionProvider / IRuntimeHost
            default CLR │ UnityBridge │ HybridCLR
                          │
                   Transport Layer
              Tcp / Discovery / Protocol (pure .NET)
                          │
                 Tooling Ecosystem
     Console UI / Editor window / CLI / MCP / Completion / Formatter
```

## Assemblies & dependency rules

| asmdef | Depends on | Notes |
|---|---|---|
| `Praxis.Core` | none (noEngineReferences, netstandard2.1) | Language core, pure C#, zero Unity |
| `Praxis.Transport` | Core (noEngineReferences) | Wire protocol + TCP/UDP, shared with the CLI by source |
| `Praxis.UnityBridge` | Core + Transport | The **only** assembly referencing UnityEngine |
| `Praxis.Console` | Core + UnityBridge + uGUI | In-game console |
| `Praxis.Editor` | all (Editor platform) | Editor window |

`Transport/Protocol` and `Transport/Tcp` (including `PraxisClient`) have **zero UnityEngine references**; the same source is compiled into both the Unity asmdef and the `Tools/Praxis.Cli` csproj via `<Compile Include>` — one protocol implementation, no drift.

## Core execution layers

```
StatementInterpreter / ExpressionEvaluator
        → Binder (→ ConversionEngine → overload scoring → selection)
        → IInvoker (Method/Field/Property/Indexer/Constructor + LValue)
        → IReflectionProvider (+ MemberCache)
        → CLR
```

- **ExpressionEvaluator / StatementInterpreter**: tree-walking visitors that only go through the binder/invoker layer, never reflect directly.
- **ConversionEngine**: all conversions (implicit numeric/reference/boxing/nullable/enum/user op_Implicit) sit apart from overload resolution (mirroring Roslyn's separation).
- **IReflectionProvider**: the single reflection entry point for the binder. A `CompositeReflectionProvider` can layer HybridCLR hot-update resolution or name deobfuscation; `MemberCache` invalidates by `TypeContext.Version`.

## Execution Pipeline

```
Input → Preprocess(alias/macro/…) → Parse(AstCache) → Bind → Optimize → Execute → Format
```

`IPipelineStage` middleware lets a host insert telemetry/tracing/AI-rewrite stages without touching the evaluator. `AstCache` caches ASTs by source-text hash (a polled expression parses once). Shipped plugin: `AliasStage` (alias/macro expansion).

## Contexts

| Component | Responsibility | Lifetime |
|---|---|---|
| TypeContext | Assemblies + type registry + version (incremental refresh on AssemblyLoad/HybridCLR) | Process |
| RuntimeContext | ReflectionProvider / formatter chain | Host |
| VariableScope | Variables + `ans` (parent-chained) | Session |
| ImportScope | usings | Session |
| SessionContext | Variables + imports + history + aliases | Per connection / console |
| EvaluationContext | Per-evaluation transient (timeout/cancel/iteration count) | Per evaluation |

The default host exposes a single shared session (agents rely on `var x` persisting across calls); `CreateChild` produces per-connection sessions (`options.scope` in the protocol is reserved for this).

## RuntimeBridge (the only Unity layer)

- `PraxisService.Start(config)` → a DontDestroyOnLoad GameObject with `PraxisServiceBehaviour`.
- Socket I/O runs on background threads; `EvalScheduler` is a main-thread job queue drained each `Update()` under `MaxEvalsPerFrame` + `FrameBudgetMs`. Eval, complete, and watch all marshal through it.
- A Unity object formatter renders Vector3/GameObject/Transform/Color nicely; an `AppDomain.AssemblyLoad` hook keeps HybridCLR hot-update assemblies visible.

## IL2CPP / HybridCLR

- The interpreter uses only safe reflection (no Emit / Expression.Compile / JIT).
- The package `link.xml` preserves the Core/Transport/UnityBridge/Console assemblies.
- **Integration notes** (from on-device verification, see `integration-guide.md`): an assembly nothing references is never built or loaded; debugged game types need a game-side link.xml or `[Preserve]`.
