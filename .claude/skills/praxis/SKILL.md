---
name: praxis
description: >-
  Use when the task is about a RUNNING Unity game or app — inspecting, debugging,
  observing, or modifying live runtime state. Triggers: "why is X happening in-game",
  "the enemy won't die / the door won't open / nothing spawns", "check/print/change
  a value in the running build", "what's in the scene right now", "how many X are
  active", "watch this value while it runs", "reproduce this at runtime", debugging on
  device or in Play Mode, or driving the game from an AI agent. Praxis evaluates live C#
  inside the running Unity process — via the MCP tools (praxis_eval, praxis_discover,
  praxis_context_info, praxis_workspace_snapshot, praxis_observe) or the `praxis` CLI.
  Do NOT use for editing source files, compiling, static code reading, or anything about
  code that is not currently running.
---

# Praxis — driving a running Unity game

Praxis executes C# **inside a live Unity process**. Use it for questions about what the
running game is doing *now* — not about source on disk. Prefer the MCP tools
(`praxis_eval` / `praxis_discover` / `praxis_context_info` / `praxis_workspace_snapshot` /
`praxis_observe`); otherwise the `praxis` CLI. Default endpoint `127.0.0.1:9977`.

**Read the full playbook: [`Docs/agent-praxis-guide.md`](../../../Docs/agent-praxis-guide.md).**
It has the connection preconditions, error codes, and language quirks in detail. Essentials:

1. **Connect first.** `praxis_discover` → `praxis_context_info`. If nothing/refused, **stop and
   tell the user the likely precondition** (game not running / release build / not same LAN /
   loopback-only / wrong endpoint) — don't loop.
2. **Orient** with `praxis_workspace_snapshot` (scenes, hierarchy, vars, frame, memory). Read
   names from it; don't guess `GameObject.Find("...")` strings.
3. **Observe** values over time with `praxis_observe` — not an `eval` poll loop.
4. **Read before you mutate** with `praxis_eval`; batch with LINQ. Mutations are real and
   immediate — say what you changed.
5. **Self-correct from the positioned error** (`FE0301` missing using, `FE0304`
   member-not-found/stripped, `FE0402/0403` null/cast, `FE0404` loop cap) — don't thrash.

**Quirks that waste turns:** no `await` (use `.Result` / `.GetAwaiter().GetResult()`); you
can't declare types (that's HybridCLR's job); `var x = e;` returns nothing — write the bare
expression; the session persists (`using`s, vars, `ans`); fully-qualify or add a `using`.
Runs on the Unity main thread, frame-budgeted, iteration-capped.
