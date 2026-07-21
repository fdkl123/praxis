# Praxis — AI Execution Engine for Unity

**Run C# live inside your running game — from the in-game console, your terminal, the Unity Editor, or an AI agent.**

Praxis is an embedded C# runtime for Unity: a self-built, reflection-based interpreter (no Roslyn, no codegen — **IL2CPP & HybridCLR compatible**) that evaluates C# expressions and statements against your live game state. Inspect and mutate objects, run LINQ and control flow, batch-edit the scene, and let AI coding agents execute, observe, and fix code in the actual running build.

## Why Praxis

- **Four ways in, one runtime** — in-game console, TCP + CLI, Editor window, and an **MCP server** so AI agents (Claude Code, etc.) drive your game directly.
- **Real C#, not a toy DSL** — expressions, statements, `if`/`for`/`foreach`/`while`, generics, lambdas, LINQ, string interpolation, tuples. Session variables persist across calls.
- **Works on device** — verified on Android/IL2CPP (ARM64). The interpreter uses only safe reflection; no JIT.
- **Built for AI** — `workspace_snapshot` gives an agent the whole scene/hierarchy/state in one call; `observe` streams a value over time. Collaborative debugging: a teammate on the phone and an AI on a laptop share the same live session.

## Quick start

```csharp
// In your game (development builds only):
#if !PRAXIS_DISABLE
Praxis.Unity.PraxisService.Start(new Praxis.Unity.PraxisServiceConfig { InstallConsole = true });
Praxis.Ui.PraxisConsole.Install();
#endif
```

Open the in-game console: backquote key (desktop), the on-screen `>_` button, or a three-finger hold (mobile). Type any C#:

```csharp
UnityEngine.Time.frameCount
var weak = FindObjectsOfType<Enemy>().Where(e => e.hp < 10).ToList();
foreach (var e in weak) e.hp = 100;
```

From your terminal:

```bash
praxis discover                                   # find running games on the LAN
praxis eval 127.0.0.1:9977 -e "UnityEngine.Time.frameCount"
praxis repl 127.0.0.1:9977                         # interactive
```

For AI agents (MCP):

```bash
claude mcp add praxis -- praxis mcp --default-endpoint 127.0.0.1:9977
```

## Documentation

See [`Docs/`](Docs/README.md): language reference, architecture, wire protocol, CLI & MCP reference, and the integration guide.

## Layout

- `Packages/com.praxis.runtime/` — the UPM package (the product)
  - `Core/` — language core, pure C#, zero Unity dependency
  - `Transport/` — wire protocol + TCP/UDP (pure .NET, shared with the CLI by source)
  - `RuntimeBridge/` — the only Unity-aware layer
  - `UI/Console/`, `Editor/`, `Tests/`, `Samples~/`
- `Tools/Praxis.Cli/` — the `praxis` dotnet tool (net9.0), with the MCP server built in
- `Assets/` — the sandbox/demo project

## Security

Praxis is a development tool: it opens a LAN TCP service that executes arbitrary C# in your process. It **refuses to start outside development builds / the Editor** unless you explicitly opt in, and ships a `PRAXIS_DISABLE` define that strips the entire package from release builds. There is no TLS — do not expose it to untrusted networks. See the integration guide.

## License

See [LICENSE](LICENSE).
