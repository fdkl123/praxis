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

## AI skill (Claude Code)

This repo ships a Claude Code **skill** at [`.claude/skills/praxis/SKILL.md`](.claude/skills/praxis/SKILL.md).
It teaches an agent to reach for Praxis on "debug the running game" tasks and to use it well:
connect first (and what to do when the game isn't reachable), orient with a `workspace_snapshot`,
form a hypothesis, `observe` values over time, `eval` to verify/act, and self-correct from Praxis's
positioned errors — plus the interpreter's quirks (no `await`, `var x = …` returns nothing, session
persistence, fully-qualify or `using`, …) so it doesn't waste turns.

**How to use it:**

1. Register the MCP server (above) so the agent has the `praxis_*` tools.
2. Make the skill available to Claude Code — it's a project skill:
   - Working in this repo, it's picked up automatically from `.claude/skills/`.
   - To use it from *another* Unity project, copy the `.claude/skills/praxis/` folder into that
     project's `.claude/skills/`, or into `~/.claude/skills/` to enable it globally.
3. Then just ask naturally — "why aren't the enemies dying in the running game?", "what's in the
   scene right now?", "watch the player's HP for 3 seconds" — and the agent will drive Praxis
   (discover → snapshot → observe → eval) instead of guessing from source.

The skill needs a **running** dev build / Play Mode with the service started (see Quick start); if
nothing is reachable it will tell you which precondition is missing rather than spin.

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
