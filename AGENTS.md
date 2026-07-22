# AGENTS.md — Praxis (AI Execution Engine for Unity)

Cross-tool agent instructions for this repo. Codex and other agents that read `AGENTS.md`
should follow this; the same guidance is mirrored for Claude Code (`.claude/skills/praxis/`),
Cursor (`.cursor/rules/praxis.mdc`), and Trae (`.trae/rules/project_rules.md`). The canonical,
full version lives in **[`Docs/agent-praxis-guide.md`](Docs/agent-praxis-guide.md)** — read it
before a debugging session.

## What this repo is

Praxis is an embedded C# runtime for Unity: a reflection-based interpreter (no Roslyn/codegen,
IL2CPP & HybridCLR compatible) that evaluates C# against a **live** Unity process, plus four
surfaces (in-game console, TCP+CLI, Editor window, MCP server).

## Debugging a running Unity game → use Praxis

When the task is about what a **running** game is doing now — "why is X happening in-game",
"nothing spawns", "check/change a value in the running build", "what's in the scene now",
"watch this value while it runs", runtime / Play Mode / on-device debugging — drive the live
process with Praxis instead of guessing from source. Prefer the MCP tools (`praxis_eval` /
`praxis_discover` / `praxis_context_info` / `praxis_workspace_snapshot` / `praxis_observe`);
otherwise the `praxis` CLI. Default endpoint `127.0.0.1:9977`. Essentials:

1. **Connect first.** `praxis_discover` → `praxis_context_info`. If nothing / refused, **stop
   and tell the user the likely precondition** (game not running / release build / not same LAN /
   loopback-only / wrong endpoint) — don't loop.
2. **Orient** with `praxis_workspace_snapshot`; read object names from it, don't guess
   `GameObject.Find("...")` strings.
3. **Observe** values over time with `praxis_observe` — not an `eval` poll loop.
4. **Read before you mutate** with `praxis_eval`; batch with LINQ. Mutations are real and
   immediate — say what you changed.
5. **Self-correct from the positioned error** (`FE0301` missing using, `FE0304`
   member-not-found/stripped, `FE0402/0403` null/cast, `FE0404` loop cap) — don't thrash.

**Quirks:** no `await` (use `.Result` / `.GetAwaiter().GetResult()`); can't declare types
(HybridCLR's job); `var x = e;` returns nothing — write the bare expression; the session
persists (`using`s, vars, `ans`); fully-qualify or add a `using`. Main-thread, frame-budgeted,
iteration-capped.

To expose the `praxis_*` tools, point the agent's MCP config at `praxis mcp --default-endpoint
127.0.0.1:9977` (stdio). No MCP support? Use the `praxis` CLI — every tool has a CLI equivalent.

## Build & test (when editing the runtime itself)

- Fast core iteration (mirror of the Unity asmdefs): `dotnet test Tools/Praxis.Core.Tests`
- CLI / MCP server: `dotnet build Tools/Praxis.Cli/src/Praxis.Cli`
- Roslyn differential harness (Praxis vs real C#): `dotnet run --project Tools/Praxis.DiffTest -c Release`
  (exit code = unexpected divergences; must stay 0)
- Unity Test Runner (EditMode) is the source of truth for the same tests.
- **Do not commit** build artifacts (`Builds/`, APKs), logs, or QR images.
